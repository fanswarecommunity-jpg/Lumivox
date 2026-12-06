import React, { useState } from 'react';
import {
  CIRCLE_OFFLINE,
  CIRCLE_ONLINE,
  EXPLORE_COMMUNITIES,
  HAPPENING_EVENTS,
  KNOCK_ITEMS,
  LYRA,
  JUNO,
  ME,
  PLUGBOARD_APPS,
  SETTING_TILES,
  hexToRgba,
  shadeHex,
  type Person,
} from '../data/lumivoxData';

export const Avatar: React.FC<{
  person: Person;
  size: number;
  online?: boolean;
}> = ({ person, size, online }) => {
  const dotSize = size * 0.34;
  return (
    <div
      className="avatar"
      style={{
        width: size,
        height: size,
        background: `linear-gradient(135deg, ${shadeHex(person.hex, 0.2)} 0%, ${shadeHex(person.hex, -0.3)} 100%)`,
      }}
    >
      <span className="avatar-letter" style={{ fontSize: size * 0.42 }}>
        {person.name.slice(0, 1).toUpperCase()}
      </span>
      {online !== undefined && (
        <span
          className="avatar-dot"
          style={{
            width: dotSize,
            height: dotSize,
            background: online ? 'var(--success)' : 'var(--muted)',
          }}
        />
      )}
    </div>
  );
};

const Heading: React.FC<{ title: string; sub: string }> = ({ title, sub }) => (
  <div className="view-heading stagger-item" style={{ animationDelay: '0ms' }}>
    <div className="view-heading-title">{title}</div>
    <div className="view-heading-sub">{sub}</div>
  </div>
);

/* ---------- Circle (Friends) ---------- */
export const CircleView: React.FC<{ showToast: (msg: string) => void }> = ({ showToast }) => {
  let idx = 1;
  return (
    <>
      <Heading title="Your Circle" sub="See who's around and jump into a chat." />
      <div className="view-section stagger-item" style={{ animationDelay: `${Math.min(idx++, 14) * 45}ms` }}>
        ONLINE — {CIRCLE_ONLINE.length}
      </div>
      {CIRCLE_ONLINE.map((p) => (
        <PersonCard key={p.name} person={p} online delay={Math.min(idx++, 14) * 45} showToast={showToast} />
      ))}
      <div className="view-section stagger-item" style={{ animationDelay: `${Math.min(idx++, 14) * 45}ms` }}>
        OFFLINE — {CIRCLE_OFFLINE.length}
      </div>
      {CIRCLE_OFFLINE.map((p) => (
        <PersonCard key={p.name} person={p} online={false} delay={Math.min(idx++, 14) * 45} showToast={showToast} />
      ))}
    </>
  );
};

const PersonCard: React.FC<{
  person: Person;
  online: boolean;
  delay: number;
  showToast: (msg: string) => void;
}> = ({ person, online, delay, showToast }) => (
  <div className="lv-card stagger-item" style={{ animationDelay: `${delay}ms` }}>
    <div className="row3">
      <Avatar person={person} size={44} online={online} />
      <div className="row3-mid">
        <div className="row3-title">{person.name}</div>
        <div className="row3-sub">{online ? (person.status || 'Online') : 'Offline'}</div>
      </div>
      <div className="row3-right">
        <button
          type="button"
          className="lv-btn ghost"
          style={{ padding: '8px 12px', marginLeft: 6 }}
          title="Message"
          onClick={() => showToast(`💬 Opening a chat with ${person.name}…`)}
        >
          💬
        </button>
        <button
          type="button"
          className="lv-btn ghost"
          style={{ padding: '8px 12px', marginLeft: 6 }}
          title="More"
          onClick={() => showToast(`${person.name}: mute, block and nickname options live here.`)}
        >
          ⋯
        </button>
      </div>
    </div>
  </div>
);

/* ---------- Knocks (Message requests) ---------- */
export const KnocksView: React.FC<{ showToast: (msg: string) => void }> = ({ showToast }) => {
  const [items, setItems] = useState(KNOCK_ITEMS);
  const [dismissing, setDismissing] = useState<Record<string, boolean>>({});

  const handleDismiss = (name: string, msg: string) => {
    if (dismissing[name]) return;
    setDismissing((prev) => ({ ...prev, [name]: true }));
    showToast(msg);
    window.setTimeout(() => {
      setItems((prev) => prev.filter((it) => it.person.name !== name));
    }, 280);
  };

  return (
    <>
      <Heading title="Knocks" sub="Accept to start chatting, or ignore quietly." />
      {items.length === 0 ? (
        <div
          className="stagger-item"
          style={{ fontSize: 16, color: 'var(--muted)', marginTop: 30, animationDelay: '0ms' }}
        >
          ✨ You&apos;re all caught up.
        </div>
      ) : (
        items.map((item, i) => (
          <div
            key={item.person.name}
            className={`lv-card stagger-item ${dismissing[item.person.name] ? 'dismissing' : ''}`}
            style={{ animationDelay: `${Math.min(i + 1, 14) * 45}ms` }}
          >
            <div className="row3">
              <Avatar person={item.person} size={44} />
              <div className="row3-mid">
                <div className="row3-title">{item.person.name}</div>
                <div className="row3-sub">{item.note}</div>
              </div>
              <div className="row3-right">
                <button
                  type="button"
                  className="lv-btn primary"
                  style={{ padding: '8px 16px', marginLeft: 6 }}
                  onClick={() => handleDismiss(item.person.name, `✓ ${item.person.name} added to your Circle`)}
                >
                  Accept
                </button>
                <button
                  type="button"
                  className="lv-btn ghost"
                  style={{ padding: '8px 14px', marginLeft: 6 }}
                  onClick={() => handleDismiss(item.person.name, `${item.person.name}'s knock was ignored`)}
                >
                  Ignore
                </button>
              </div>
            </div>
          </div>
        ))
      )}
    </>
  );
};

/* ---------- Voice Lounge ---------- */
const EQ_DURATIONS = [320, 440, 290, 500, 360];

const VoiceTile: React.FC<{ person: Person; speaking: boolean; muted: boolean }> = ({
  person,
  speaking,
  muted,
}) => (
  <div
    className={`voice-tile ${speaking ? 'speaking' : ''}`}
    style={{
      background: `linear-gradient(150deg, ${hexToRgba(person.hex, 0.314)} 0%, ${hexToRgba(person.hex, 0.07)} 100%)`,
    }}
  >
    <Avatar person={person} size={62} />
    <div className="voice-name">{person.name + (muted ? '  🔇' : '')}</div>
    {speaking ? (
      <div className="equalizer">
        {EQ_DURATIONS.map((dur, idx) => (
          <div
            key={idx}
            className="eq-bar"
            style={{ '--dur': `${dur}ms` } as React.CSSProperties}
          />
        ))}
      </div>
    ) : (
      <div style={{ height: 18 }} />
    )}
  </div>
);

export const VoiceView: React.FC<{
  roomName: string;
  showToast: (msg: string) => void;
  onLeave: () => void;
}> = ({ roomName, showToast, onLeave }) => {
  const [micOn, setMicOn] = useState(true);
  const [hear, setHear] = useState(true);

  return (
    <>
      <Heading title={roomName} sub="3 people connected • crystal clear audio" />
      <div className="voice-grid stagger-item" style={{ animationDelay: '45ms' }}>
        <VoiceTile person={LYRA} speaking muted={false} />
        <VoiceTile person={JUNO} speaking={false} muted />
        <VoiceTile person={ME} speaking={false} muted={!micOn} />
      </div>
      <div className="wrap-grid stagger-item" style={{ animationDelay: '90ms' }}>
        <button
          type="button"
          className={`lv-btn voice-chip ${micOn ? '' : 'danger'}`}
          onClick={() => setMicOn((v) => !v)}
        >
          {micOn ? '🎙  Mic on' : '🔇  Muted'}
        </button>
        <button
          type="button"
          className={`lv-btn voice-chip ${hear ? '' : 'danger'}`}
          onClick={() => setHear((v) => !v)}
        >
          {hear ? '🎧  Listening' : '🙉  Deafened'}
        </button>
        <button
          type="button"
          className="lv-btn voice-chip"
          onClick={() => showToast('🖥 Screen share will use the voice/video transport phase.')}
        >
          🖥  Share screen
        </button>
        <button type="button" className="lv-btn danger voice-chip" onClick={onLeave}>
          ⏏  Leave
        </button>
      </div>
    </>
  );
};

/* ---------- Plugboard (Apps & Integrations) ---------- */
export const PlugboardView: React.FC<{ showToast: (msg: string) => void }> = ({ showToast }) => {
  const [enabled, setEnabled] = useState<Record<string, boolean>>(() =>
    Object.fromEntries(PLUGBOARD_APPS.map((a) => [a.name, a.on])),
  );

  const toggle = (name: string) => {
    setEnabled((prev) => {
      const next = !prev[name];
      showToast(`${name} ${next ? 'enabled' : 'disabled'}`);
      return { ...prev, [name]: next };
    });
  };

  return (
    <>
      <Heading title="Plugboard" sub="Switch tools on and off for the whole Collective." />
      {PLUGBOARD_APPS.map((app, i) => {
        const isOn = enabled[app.name];
        return (
          <div
            key={app.name}
            className="lv-card stagger-item"
            style={{ animationDelay: `${Math.min(i + 1, 14) * 45}ms` }}
          >
            <div className="row3">
              <div
                className="icon-badge"
                style={{ background: `linear-gradient(125deg, ${app.a} 0%, ${app.b} 100%)` }}
              >
                {app.glyph}
              </div>
              <div className="row3-mid">
                <div className="row3-title">{app.name}</div>
                <div className="row3-sub">{app.desc}</div>
              </div>
              <button
                type="button"
                role="switch"
                aria-checked={isOn}
                className={`lv-switch ${isOn ? 'checked' : ''}`}
                onClick={() => toggle(app.name)}
              >
                <span className="lv-switch-on" />
                <span className="lv-switch-knob" />
              </button>
            </div>
          </div>
        );
      })}
    </>
  );
};

/* ---------- Happenings (Events) ---------- */
export const HappeningsView: React.FC<{ showToast: (msg: string) => void }> = ({ showToast }) => {
  const [interested, setInterested] = useState<Record<string, boolean>>({});

  const toggle = (title: string) => {
    setInterested((prev) => {
      const next = !prev[title];
      showToast(next ? `We'll remind you about ${title}` : 'Reminder removed');
      return { ...prev, [title]: next };
    });
  };

  return (
    <>
      <Heading title="Happenings" sub="Plan it, join it, remember it." />
      {HAPPENING_EVENTS.map((ev, i) => {
        const isOn = Boolean(interested[ev.title]);
        return (
          <div
            key={ev.title}
            className="lv-card stagger-item"
            style={{ animationDelay: `${Math.min(i + 1, 14) * 45}ms` }}
          >
            <div className="row3">
              <div className="date-badge">
                <span className="date-badge-mon">{ev.mon}</span>
                <span className="date-badge-day">{ev.day}</span>
              </div>
              <div className="row3-mid">
                <div className="row3-title">{ev.title}</div>
                <div className="row3-sub">{ev.desc}</div>
              </div>
              <button
                type="button"
                className={`lv-btn ${isOn ? 'accent' : ''}`}
                style={{ padding: '8px 14px', marginLeft: 6 }}
                onClick={() => toggle(ev.title)}
              >
                {isOn ? '★  Interested' : '☆  Interested'}
              </button>
            </div>
          </div>
        );
      })}
    </>
  );
};

/* ---------- Explore ---------- */
export const ExploreView: React.FC<{ showToast: (msg: string) => void }> = ({ showToast }) => {
  const [joined, setJoined] = useState<Record<string, boolean>>({});

  return (
    <>
      <Heading title="Explore" sub="Communities that match your wavelength." />
      <div className="wrap-grid stagger-item" style={{ animationDelay: '45ms' }}>
        {EXPLORE_COMMUNITIES.map((c) => {
          const isJoined = Boolean(joined[c.name]);
          return (
            <div key={c.name} className="lv-card lv-tile" style={{ width: 250 }}>
              <div
                className="tile-banner"
                style={{ background: `linear-gradient(125deg, ${c.a} 0%, ${c.b} 100%)` }}
              >
                {c.glyph}
              </div>
              <div className="tile-title">{c.name}</div>
              <div className="tile-sub">{c.desc}</div>
              <div className="tile-footer">
                <button
                  type="button"
                  className={`lv-btn ${isJoined ? '' : 'primary'}`}
                  style={{ width: '100%', padding: '8px 0' }}
                  onClick={() => {
                    setJoined((prev) => ({ ...prev, [c.name]: true }));
                    showToast(`Welcome to ${c.name}!`);
                  }}
                >
                  {isJoined ? '✓ Joined' : 'Join'}
                </button>
              </div>
            </div>
          );
        })}
      </div>
    </>
  );
};

/* ---------- Settings ---------- */
export const SettingsView: React.FC<{ showToast: (msg: string) => void }> = ({ showToast }) => (
  <>
    <Heading title="Settings" sub="Everything about you, in one place." />
    <div className="wrap-grid stagger-item" style={{ animationDelay: '45ms' }}>
      {SETTING_TILES.map((s) => (
        <div
          key={s.name}
          className="lv-card lv-tile"
          style={{ width: 200 }}
          onClick={() => showToast(`${s.name} opens in the next build.`)}
        >
          <div className="tile-glyph">{s.glyph}</div>
          <div className="tile-title">{s.name}</div>
          <div className="tile-sub">{s.desc}</div>
        </div>
      ))}
    </div>
  </>
);

/* ---------- Create Server ---------- */
export const CreateServerView: React.FC<{ showToast: (msg: string) => void }> = ({ showToast }) => {
  const [name, setName] = useState('');

  const handleLaunch = () => {
    const trimmed = name.trim();
    showToast(
      trimmed.length === 0
        ? 'Pick a name first ✎'
        : `“${trimmed}” will exist once the backend is connected.`,
    );
  };

  return (
    <>
      <Heading title="Create your space" sub="Give your community a name — you can change everything later." />
      <div className="lv-card stagger-item" style={{ padding: 22, animationDelay: '45ms' }}>
        <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-start' }}>
          <input
            type="text"
            className="lv-input create-name"
            placeholder="Name your server"
            value={name}
            onChange={(e) => setName(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter') handleLaunch();
            }}
          />
          <button
            type="button"
            className="lv-btn primary"
            style={{ padding: '8px 22px', marginTop: 14 }}
            onClick={handleLaunch}
          >
            Launch it  ✦
          </button>
        </div>
      </div>
    </>
  );
};
