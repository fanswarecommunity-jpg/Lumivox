using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Lumivox.Shared.Contracts;
using NAudio.Codecs;
using NAudio.Wave;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;

namespace Lumivox.Services;

public interface IVoiceService : IAsyncDisposable
{
    bool IsConnected { get; }
    bool IsMuted { get; }
    bool IsDeafened { get; }
    bool IsSpeaking { get; }
    Guid? ActiveChannelId { get; }

    IReadOnlyList<string> GetInputDevices();
    IReadOnlyList<string> GetOutputDevices();
    void SetDevices(string? inputDevice, string? outputDevice);

    Task JoinAsync(Guid channelId, Guid selfUserId, CancellationToken ct = default);
    Task LeaveAsync();
    Task SetMutedAsync(bool muted);
    Task SetDeafenedAsync(bool deafened);

    event Action<bool>? SpeakingChanged;
}

/// <summary>
/// WebRTC audio transport built with SIPSorcery (pure managed RTCPeerConnection + G.711 PCMU)
/// and NAudio (WinMM device enumeration, 8kHz capture/playback, and RMS speaking detection).
/// </summary>
public sealed class VoiceService : IVoiceService
{
    private readonly RealtimeService _realtime;
    private readonly ConcurrentDictionary<Guid, RTCPeerConnection> _peers = new();

    private WaveInEvent? _waveIn;
    private WaveOutEvent? _waveOut;
    private BufferedWaveProvider? _playbackBuffer;

    private Guid _selfUserId;
    private int _inputDeviceIndex;
    private int _outputDeviceIndex;
    private bool _isSpeaking;
    private DateTimeOffset _lastVoiceActivity = DateTimeOffset.MinValue;

    public bool IsConnected => ActiveChannelId.HasValue;
    public bool IsMuted { get; private set; }
    public bool IsDeafened { get; private set; }
    public bool IsSpeaking => _isSpeaking;
    public Guid? ActiveChannelId { get; private set; }

    public event Action<bool>? SpeakingChanged;

    public VoiceService(RealtimeService realtime)
    {
        _realtime = realtime;
        _realtime.ReceiveVoiceSignal += OnVoiceSignalReceived;
    }

    public IReadOnlyList<string> GetInputDevices()
    {
        var list = new List<string>();
        try
        {
            for (int i = 0; i < WaveIn.DeviceCount; i++)
                list.Add(WaveIn.GetCapabilities(i).ProductName);
        }
        catch
        {
            // No audio device available
        }
        if (list.Count == 0) list.Add("Default Microphone");
        return list;
    }

    public IReadOnlyList<string> GetOutputDevices()
    {
        var list = new List<string>();
        try
        {
            for (int i = 0; i < WaveOut.DeviceCount; i++)
                list.Add(WaveOut.GetCapabilities(i).ProductName);
        }
        catch
        {
            // No audio device available
        }
        if (list.Count == 0) list.Add("Default Speakers");
        return list;
    }

    public void SetDevices(string? inputDevice, string? outputDevice)
    {
        var inputs = GetInputDevices();
        var outputs = GetOutputDevices();
        _inputDeviceIndex = inputDevice is not null ? Math.Max(0, inputs.ToList().IndexOf(inputDevice)) : 0;
        _outputDeviceIndex = outputDevice is not null ? Math.Max(0, outputs.ToList().IndexOf(outputDevice)) : 0;
    }

    public async Task JoinAsync(Guid channelId, Guid selfUserId, CancellationToken ct = default)
    {
        await LeaveAsync();

        _selfUserId = selfUserId;
        ActiveChannelId = channelId;
        IsMuted = false;
        IsDeafened = false;

        StartAudioDevices();
        await _realtime.JoinVoiceAsync(channelId, ct);

        // Broadcast offer intent so existing room peers can establish WebRTC audio sessions
        var pc = CreatePeerConnection(channelId, Guid.Empty);
        var offer = pc.createOffer(null);
        await pc.setLocalDescription(offer);
        var payload = JsonSerializer.Serialize(new { type = "offer", sdp = offer.sdp });
        await _realtime.SendVoiceSignalAsync(new VoiceSignalDto(channelId, selfUserId, null, "offer", payload), ct);
    }

    public async Task LeaveAsync()
    {
        var prev = ActiveChannelId;
        ActiveChannelId = null;

        StopAudioDevices();

        foreach (var pc in _peers.Values)
        {
            try { pc.Close("left"); pc.Dispose(); } catch { }
        }
        _peers.Clear();

        if (_isSpeaking)
        {
            _isSpeaking = false;
            SpeakingChanged?.Invoke(false);
        }

        if (prev.HasValue)
        {
            await _realtime.LeaveVoiceAsync(prev.Value);
        }
    }

    public async Task SetMutedAsync(bool muted)
    {
        IsMuted = muted;
        if (muted && _isSpeaking)
        {
            _isSpeaking = false;
            SpeakingChanged?.Invoke(false);
        }

        if (ActiveChannelId.HasValue)
            await _realtime.UpdateVoiceStateAsync(ActiveChannelId.Value, IsMuted, IsDeafened, _isSpeaking);
    }

    public async Task SetDeafenedAsync(bool deafened)
    {
        IsDeafened = deafened;
        if (deafened) IsMuted = true;

        if (ActiveChannelId.HasValue)
            await _realtime.UpdateVoiceStateAsync(ActiveChannelId.Value, IsMuted, IsDeafened, false);
    }

    private RTCPeerConnection CreatePeerConnection(Guid channelId, Guid remoteUserId)
    {
        var config = new RTCConfiguration
        {
            iceServers = [new RTCIceServer { urls = "stun:stun.l.google.com:19302" }]
        };

        var pc = new RTCPeerConnection(config);
        var audioTrack = new MediaStreamTrack(
            new List<AudioFormat> { new(SDPWellKnownMediaFormatsEnum.PCMU) },
            MediaStreamStatusEnum.SendRecv);
        pc.addTrack(audioTrack);

        pc.onicecandidate += candidate =>
        {
            if (candidate is null || ActiveChannelId != channelId) return;
            var json = JsonSerializer.Serialize(new
            {
                candidate = candidate.candidate,
                sdpMid = candidate.sdpMid,
                sdpMLineIndex = candidate.sdpMLineIndex
            });
            _ = _realtime.SendVoiceSignalAsync(new VoiceSignalDto(channelId, _selfUserId, remoteUserId == Guid.Empty ? null : remoteUserId, "ice", json));
        };

        pc.OnRtpPacketReceived += (_, mediaType, rtpPacket) =>
        {
            if (mediaType != SDPMediaTypesEnum.audio || IsDeafened || _playbackBuffer is null)
                return;

            var payload = rtpPacket.Payload;
            var pcm = new byte[payload.Length * 2];
            for (int i = 0; i < payload.Length; i++)
            {
                short sample = MuLawDecoder.MuLawToLinearSample(payload[i]);
                pcm[i * 2] = (byte)(sample & 0xFF);
                pcm[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }
            _playbackBuffer.AddSamples(pcm, 0, pcm.Length);
        };

        _peers[remoteUserId] = pc;
        return pc;
    }

    private async void OnVoiceSignalReceived(VoiceSignalDto signal)
    {
        if (ActiveChannelId != signal.ChannelId || signal.FromUserId == _selfUserId)
            return;

        try
        {
            using var doc = JsonDocument.Parse(signal.Payload);
            var root = doc.RootElement;

            if (signal.Kind == "offer" && root.TryGetProperty("sdp", out var offerSdp))
            {
                var pc = CreatePeerConnection(signal.ChannelId, signal.FromUserId);
                pc.setRemoteDescription(new RTCSessionDescriptionInit
                {
                    type = RTCSdpType.offer,
                    sdp = offerSdp.GetString()
                });
                var answer = pc.createAnswer(null);
                await pc.setLocalDescription(answer);
                var payload = JsonSerializer.Serialize(new { type = "answer", sdp = answer.sdp });
                await _realtime.SendVoiceSignalAsync(new VoiceSignalDto(signal.ChannelId, _selfUserId, signal.FromUserId, "answer", payload));
            }
            else if (signal.Kind == "answer" && root.TryGetProperty("sdp", out var answerSdp))
            {
                if (_peers.TryGetValue(Guid.Empty, out var pending) || _peers.TryGetValue(signal.FromUserId, out pending))
                {
                    pending.setRemoteDescription(new RTCSessionDescriptionInit
                    {
                        type = RTCSdpType.answer,
                        sdp = answerSdp.GetString()
                    });
                }
            }
            else if (signal.Kind == "ice" && root.TryGetProperty("candidate", out var candEl))
            {
                if (_peers.TryGetValue(signal.FromUserId, out var pc) || _peers.TryGetValue(Guid.Empty, out pc))
                {
                    pc.addIceCandidate(new RTCIceCandidateInit
                    {
                        candidate = candEl.GetString(),
                        sdpMid = root.TryGetProperty("sdpMid", out var m) ? m.GetString() : null,
                        sdpMLineIndex = root.TryGetProperty("sdpMLineIndex", out var idx) ? (ushort)idx.GetInt32() : (ushort)0
                    });
                }
            }
        }
        catch
        {
            // Ignore malformed signaling packets
        }
    }

    private void StartAudioDevices()
    {
        try
        {
            var format = new WaveFormat(8000, 16, 1);
            _playbackBuffer = new BufferedWaveProvider(format) { DiscardOnBufferOverflow = true };

            if (WaveOut.DeviceCount > 0)
            {
                _waveOut = new WaveOutEvent { DeviceNumber = Math.Min(_outputDeviceIndex, WaveOut.DeviceCount - 1) };
                _waveOut.Init(_playbackBuffer);
                _waveOut.Play();
            }

            if (WaveIn.DeviceCount > 0)
            {
                _waveIn = new WaveInEvent
                {
                    DeviceNumber = Math.Min(_inputDeviceIndex, WaveIn.DeviceCount - 1),
                    WaveFormat = format,
                    BufferMilliseconds = 20
                };
                _waveIn.DataAvailable += OnMicDataAvailable;
                _waveIn.StartRecording();
            }
        }
        catch
        {
            // Graceful fallback when running without Windows audio hardware
        }
    }

    private void OnMicDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (IsMuted || e.BytesRecorded < 2)
            return;

        int sampleCount = e.BytesRecorded / 2;
        var ulaw = new byte[sampleCount];
        double sumSquares = 0;

        for (int i = 0; i < sampleCount; i++)
        {
            short sample = BitConverter.ToInt16(e.Buffer, i * 2);
            double norm = sample / 32768.0;
            sumSquares += norm * norm;
            ulaw[i] = MuLawEncoder.LinearToMuLawSample(sample);
        }

        double rms = Math.Sqrt(sumSquares / sampleCount);
        bool activeNow = rms > 0.02;
        if (activeNow)
            _lastVoiceActivity = DateTimeOffset.UtcNow;

        bool speaking = activeNow || (DateTimeOffset.UtcNow - _lastVoiceActivity) < TimeSpan.FromMilliseconds(350);
        if (speaking != _isSpeaking)
        {
            _isSpeaking = speaking;
            SpeakingChanged?.Invoke(speaking);
            if (ActiveChannelId.HasValue)
                _ = _realtime.UpdateVoiceStateAsync(ActiveChannelId.Value, IsMuted, IsDeafened, speaking);
        }

        foreach (var pc in _peers.Values)
        {
            try
            {
                pc.SendAudio((uint)sampleCount, ulaw);
            }
            catch
            {
                // Ignore closed peer channels
            }
        }
    }

    private void StopAudioDevices()
    {
        try
        {
            if (_waveIn is not null)
            {
                _waveIn.DataAvailable -= OnMicDataAvailable;
                _waveIn.StopRecording();
                _waveIn.Dispose();
                _waveIn = null;
            }
            if (_waveOut is not null)
            {
                _waveOut.Stop();
                _waveOut.Dispose();
                _waveOut = null;
            }
            _playbackBuffer = null;
        }
        catch
        {
            // ignore
        }
    }

    public async ValueTask DisposeAsync()
    {
        _realtime.ReceiveVoiceSignal -= OnVoiceSignalReceived;
        await LeaveAsync();
    }
}
