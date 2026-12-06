using System.Collections.Concurrent;
using System.Text.Json;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Models;
using Microsoft.Extensions.Logging;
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
/// WebRTC mesh audio transport built with SIPSorcery (RTCPeerConnection + G.711 PCMU)
/// and NAudio (WinMM device enumeration, 8kHz capture/playback, and RMS speaking detection).
/// </summary>
public sealed class VoiceService : IVoiceService
{
    private readonly RealtimeService _realtime;
    private readonly LumivoxApiClient _api;
    private readonly ILogger<VoiceService> _logger;
    private readonly ConcurrentDictionary<Guid, RTCPeerConnection> _peers = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentQueue<RTCIceCandidateInit>> _pendingIce = new();
    private readonly SemaphoreSlim _signalLock = new(1, 1);

    private IReadOnlyList<IceServerDto> _iceServers = [new IceServerDto("stun:stun.l.google.com:19302")];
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

    public VoiceService(RealtimeService realtime, LumivoxApiClient api, ILogger<VoiceService> logger)
    {
        _realtime = realtime;
        _api = api;
        _logger = logger;
        _realtime.ReceiveVoiceSignal += OnVoiceSignalReceived;
        _realtime.VoiceParticipantsUpdated += OnVoiceParticipantsUpdated;
    }

    public IReadOnlyList<string> GetInputDevices()
    {
        var list = new List<string>();
        try
        {
            for (int i = 0; i < WaveIn.DeviceCount; i++)
                list.Add(WaveIn.GetCapabilities(i).ProductName);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to enumerate audio input devices");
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
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to enumerate audio output devices");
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
        if (selfUserId == Guid.Empty)
            throw new InvalidOperationException("Cannot join voice channel without an authenticated user ID.");

        await LeaveAsync();

        _selfUserId = selfUserId;
        ActiveChannelId = channelId;
        IsMuted = false;
        IsDeafened = false;

        _iceServers = await _api.GetIceServersAsync(ct);
        StartAudioDevices();
        await _realtime.JoinVoiceAsync(channelId, ct);
    }

    public async Task LeaveAsync()
    {
        var prev = ActiveChannelId;
        ActiveChannelId = null;

        StopAudioDevices();

        foreach (var kvp in _peers.ToArray())
        {
            RemovePeer(kvp.Key);
        }
        _pendingIce.Clear();

        if (_isSpeaking)
        {
            _isSpeaking = false;
            SpeakingChanged?.Invoke(false);
        }

        if (prev.HasValue)
        {
            try
            {
                await _realtime.LeaveVoiceAsync(prev.Value);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Error leaving voice channel {ChannelId}", prev.Value);
            }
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

    private async void OnVoiceParticipantsUpdated(Guid channelId, List<VoiceParticipantDto> participants)
    {
        if (ActiveChannelId != channelId || _selfUserId == Guid.Empty)
            return;

        try
        {
            var activeIds = participants.Select(p => p.UserId).ToHashSet();

            // Clean up peers that left the voice channel
            foreach (var existingPeerId in _peers.Keys.ToArray())
            {
                if (!activeIds.Contains(existingPeerId))
                {
                    RemovePeer(existingPeerId);
                }
            }

            // Deterministic mesh initiator: larger UserId sends the WebRTC offer to smaller UserId
            foreach (var p in participants)
            {
                if (p.UserId == _selfUserId || p.UserId == Guid.Empty)
                    continue;

                if (_peers.ContainsKey(p.UserId))
                    continue;

                if (_selfUserId.CompareTo(p.UserId) > 0)
                {
                    await InitiateOfferAsync(channelId, p.UserId);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed reconciling voice participants in channel {ChannelId}", channelId);
        }
    }

    private async Task InitiateOfferAsync(Guid channelId, Guid remoteUserId)
    {
        await _signalLock.WaitAsync();
        try
        {
            if (ActiveChannelId != channelId || _peers.ContainsKey(remoteUserId))
                return;

            var pc = CreatePeerConnection(channelId, remoteUserId);
            var offer = pc.createOffer(null);
            await pc.setLocalDescription(offer);
            var payload = JsonSerializer.Serialize(new { type = "offer", sdp = offer.sdp });
            await _realtime.SendVoiceSignalAsync(new VoiceSignalDto(channelId, _selfUserId, remoteUserId, "offer", payload));
        }
        finally
        {
            _signalLock.Release();
        }
    }

    private RTCPeerConnection CreatePeerConnection(Guid channelId, Guid remoteUserId)
    {
        var rtcIceServers = _iceServers
            .Select(s =>
            {
                var ice = new RTCIceServer { urls = s.Urls };
                if (!string.IsNullOrWhiteSpace(s.Username)) ice.username = s.Username;
                if (!string.IsNullOrWhiteSpace(s.Credential)) ice.credential = s.Credential;
                return ice;
            })
            .ToList();

        var config = new RTCConfiguration { iceServers = rtcIceServers };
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
            _ = _realtime.SendVoiceSignalAsync(new VoiceSignalDto(channelId, _selfUserId, remoteUserId, "ice", json));
        };

        pc.onconnectionstatechange += state =>
        {
            _logger.LogDebug("WebRTC peer {RemoteUserId} state: {State}", remoteUserId, state);
            if (state is RTCPeerConnectionState.failed or RTCPeerConnectionState.closed)
            {
                RemovePeer(remoteUserId);
            }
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
        if (ActiveChannelId != signal.ChannelId ||
            signal.FromUserId == Guid.Empty ||
            signal.FromUserId == _selfUserId)
            return;

        if (signal.TargetUserId.HasValue && signal.TargetUserId.Value != _selfUserId)
            return;

        await _signalLock.WaitAsync();
        try
        {
            using var doc = JsonDocument.Parse(signal.Payload);
            var root = doc.RootElement;

            if (signal.Kind == "offer" && root.TryGetProperty("sdp", out var offerSdp))
            {
                RemovePeer(signal.FromUserId);
                var pc = CreatePeerConnection(signal.ChannelId, signal.FromUserId);
                pc.setRemoteDescription(new RTCSessionDescriptionInit
                {
                    type = RTCSdpType.offer,
                    sdp = offerSdp.GetString()
                });
                FlushPendingIce(signal.FromUserId, pc);

                var answer = pc.createAnswer(null);
                await pc.setLocalDescription(answer);
                var payload = JsonSerializer.Serialize(new { type = "answer", sdp = answer.sdp });
                await _realtime.SendVoiceSignalAsync(new VoiceSignalDto(signal.ChannelId, _selfUserId, signal.FromUserId, "answer", payload));
            }
            else if (signal.Kind == "answer" && root.TryGetProperty("sdp", out var answerSdp))
            {
                if (_peers.TryGetValue(signal.FromUserId, out var pc))
                {
                    pc.setRemoteDescription(new RTCSessionDescriptionInit
                    {
                        type = RTCSdpType.answer,
                        sdp = answerSdp.GetString()
                    });
                    FlushPendingIce(signal.FromUserId, pc);
                }
            }
            else if (signal.Kind == "ice" && root.TryGetProperty("candidate", out var candEl))
            {
                var ice = new RTCIceCandidateInit
                {
                    candidate = candEl.GetString(),
                    sdpMid = root.TryGetProperty("sdpMid", out var m) ? m.GetString() : null,
                    sdpMLineIndex = root.TryGetProperty("sdpMLineIndex", out var idx) ? (ushort)idx.GetInt32() : (ushort)0
                };

                if (_peers.TryGetValue(signal.FromUserId, out var pc))
                {
                    pc.addIceCandidate(ice);
                }
                else
                {
                    var queue = _pendingIce.GetOrAdd(signal.FromUserId, _ => new ConcurrentQueue<RTCIceCandidateInit>());
                    queue.Enqueue(ice);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed processing voice signal {Kind} from {FromUserId}", signal.Kind, signal.FromUserId);
        }
        finally
        {
            _signalLock.Release();
        }
    }

    private void FlushPendingIce(Guid remoteUserId, RTCPeerConnection pc)
    {
        if (!_pendingIce.TryRemove(remoteUserId, out var queue))
            return;

        while (queue.TryDequeue(out var ice))
        {
            try { pc.addIceCandidate(ice); } catch { }
        }
    }

    private void RemovePeer(Guid remoteUserId)
    {
        if (_peers.TryRemove(remoteUserId, out var pc))
        {
            try { pc.Close("peer_removed"); pc.Dispose(); } catch { }
        }
        _pendingIce.TryRemove(remoteUserId, out _);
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
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Audio hardware unavailable; running voice session without local audio capture/playback");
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
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error stopping audio devices");
        }
    }

    public async ValueTask DisposeAsync()
    {
        _realtime.ReceiveVoiceSignal -= OnVoiceSignalReceived;
        _realtime.VoiceParticipantsUpdated -= OnVoiceParticipantsUpdated;
        await LeaveAsync();
        _signalLock.Dispose();
    }
}
