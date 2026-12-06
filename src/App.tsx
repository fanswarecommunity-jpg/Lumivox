import React, { useCallback, useEffect, useRef, useState } from 'react';
import {
  AXEL,
  CHANNELS,
  JUNO,
  LYRA,
  ME,
  OFFLINE_MEMBERS,
  ONLINE_MEMBERS,
  REPLIES,
  formatTimeNow,
  shadeHex,
  type ChannelKey,
  type Msg,
  type Person,
} from './data/lumivoxData';
import {
  Avatar,
  CircleView,
  CreateServerView,
  ExploreView,
  HappeningsView,
  KnocksView,
  PlugboardView,
  SettingsView,
  VoiceView,
} from './components/Views';

type RailId = 'RailHome' | 'RailStarlit' | 'RailArcade' | 'RailExplore' | 'RailSettings' | 'RailAdd';
type NavId =
  | 'NavCircle'
  | 'NavKnocks'
  | 'NavFind'
  | 'ChPlaza'
  | 'ChBeacon'
  | 'ChClips'
  | 'ChStatic'
  | 'VcStarlit'
  | 'VcArcade'
  | 'NavPlugboard'
  | 'NavHappenings';

type ActiveView =
  | { kind: 'chat'; channel: ChannelKey }
  | { kind: 'circle' }
  | { kind: 'knocks' }
  | { kind: 'voice'; room: string }
  | { kind: 'plugboard' }
  | { kind: 'happenings' }
  | { kind: 'explore' }
  | { kind: 'settings' }
  | { kind: 'create' };

interface HeaderMeta {
  icon: string;
  title: string;
  desc: string;
}

function getHeaderMeta(view: ActiveView): HeaderMeta {
  switch (view.kind) {
    case 'chat': {
      const ch = CHANNELS[view.channel];
      return { icon: '#', title: ch.name, desc: ch.desc };
    }
    case 'circle':
      return { icon: '◉', title: 'Circle', desc: 'Everyone you hang out with.' };
    case 'knocks':
      return { icon: '✉', title: 'Knocks', desc: 'People who want to say hi.' };
    case 'voice':
      return { icon: '◖', title: view.room, desc: 'Voice lounge' };
    case 'plugboard':
      return { icon: '▦', title: 'Plugboard', desc: 'Bots, commands and integrations.' };
    case 'happenings':
      return { icon: '◈', title: 'Happenings', desc: 'Events across the Collective.' };
    case 'explore':
      return { icon: '⌕', title: 'Explore', desc: 'Find new communities.' };
    case 'settings':
      return { icon: '⚙', title: 'Settings', desc: 'Make Lumivox feel like yours.' };
    case 'create':
      return { icon: '＋', title: 'New server', desc: 'Start something new.' };
  }
}

export function App() {
  const [activeRail, setActiveRail] = useState<RailId>('RailStarlit');
  const [activeNav, setActiveNav] = useState<NavId>('ChPlaza');
  const [workspaceTitle, setWorkspaceTitle] = useState('Starlit Collective');
  const [view, setView] = useState<ActiveView>({ kind: 'chat', channel: 'plaza' });
  const [viewSeq, setViewSeq] = useState(0);

  const [channelMsgs, setChannelMsgs] = useState<Record<ChannelKey, Msg[]>>(() => ({
    plaza: [...CHANNELS.plaza.msgs],
    beacon: [...CHANNELS.beacon.msgs],
    clips: [...CHANNELS.clips.msgs],
    static: [...CHANNELS.static.msgs],
  }));

  const [messageInput, setMessageInput] = useState('');
  const [searchInput, setSearchInput] = useState('');
  const [typingName, setTypingName] = useState<string | null>(null);
  const [membersOpen, setMembersOpen] = useState(true);
  const [micOn, setMicOn] = useState(true);

  const [toastText, setToastText] = useState('');
  const [toastVisible, setToastVisible] = useState(false);

  const toastIdRef = useRef(0);
  const toastTimerRef = useRef<number | null>(null);
  const scrollRef = useRef<HTMLDivElement | null>(null);
  const viewRef = useRef(view);
  viewRef.current = view;
  const replyTimersRef = useRef<number[]>([]);

  const clearReplyTimers = useCallback(() => {
    for (const t of replyTimersRef.current) {
      window.clearTimeout(t);
    }
    replyTimersRef.current = [];
    setTypingName(null);
  }, []);

  useEffect(() => {
    return () => {
      clearReplyTimers();
      if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current);
    };
  }, [clearReplyTimers]);

  const showToast = useCallback((text: string) => {
    const id = ++toastIdRef.current;
    setToastText(text);
    setToastVisible(true);
    if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current);
    toastTimerRef.current = window.setTimeout(() => {
      if (toastIdRef.current === id) {
        setToastVisible(false);
      }
    }, 2400);
  }, []);

  const switchView = useCallback(
    (next: ActiveView) => {
      clearReplyTimers();
      setView(next);
      setViewSeq((s) => s + 1);
      window.requestAnimationFrame(() => {
        if (!scrollRef.current) return;
        if (next.kind === 'chat') {
          scrollRef.current.scrollTop = scrollRef.current.scrollHeight;
        } else {
          scrollRef.current.scrollTop = 0;
        }
      });
    },
    [clearReplyTimers],
  );

  const handleRailClick = (id: RailId) => {
    if (id !== 'RailAdd') setActiveRail(id);
    switch (id) {
      case 'RailHome':
        setWorkspaceTitle('Direct messages');
        setActiveNav('NavCircle');
        switchView({ kind: 'circle' });
        break;
      case 'RailStarlit':
        setWorkspaceTitle('Starlit Collective');
        setActiveNav('ChPlaza');
        switchView({ kind: 'chat', channel: 'plaza' });
        break;
      case 'RailArcade':
        setWorkspaceTitle('Arcade Den');
        setActiveNav('ChClips');
        switchView({ kind: 'chat', channel: 'clips' });
        break;
      case 'RailAdd':
        switchView({ kind: 'create' });
        break;
      case 'RailExplore':
        switchView({ kind: 'explore' });
        break;
      case 'RailSettings':
        switchView({ kind: 'settings' });
        break;
    }
  };

  const handleNavClick = (id: NavId) => {
    setActiveNav(id);
    switch (id) {
      case 'NavCircle':
        switchView({ kind: 'circle' });
        break;
      case 'NavKnocks':
        switchView({ kind: 'knocks' });
        break;
      case 'NavFind':
        switchView({ kind: 'explore' });
        break;
      case 'ChPlaza':
        switchView({ kind: 'chat', channel: 'plaza' });
        break;
      case 'ChBeacon':
        switchView({ kind: 'chat', channel: 'beacon' });
        break;
      case 'ChClips':
        switchView({ kind: 'chat', channel: 'clips' });
        break;
      case 'ChStatic':
        switchView({ kind: 'chat', channel: 'static' });
        break;
      case 'VcStarlit':
        switchView({ kind: 'voice', room: 'Starlit Lounge' });
        break;
      case 'VcArcade':
        switchView({ kind: 'voice', room: 'Arcade Den' });
        break;
      case 'NavPlugboard':
        switchView({ kind: 'plugboard' });
        break;
      case 'NavHappenings':
        switchView({ kind: 'happenings' });
        break;
    }
  };

  const scrollToEnd = () => {
    window.requestAnimationFrame(() => {
      if (scrollRef.current) {
        scrollRef.current.scrollTop = scrollRef.current.scrollHeight;
      }
    });
  };

  const sendMessage = () => {
    const text = messageInput.trim();
    if (!text || view.kind !== 'chat') return;
    const ch = view.channel;

    const myMsg: Msg = {
      id: `${ch}-${Date.now()}-${Math.random()}`,
      who: ME,
      time: formatTimeNow(),
      text,
      isNew: true,
    };

    setChannelMsgs((prev) => ({ ...prev, [ch]: [...prev[ch], myMsg] }));
    setMessageInput('');
    scrollToEnd();

    // Simulate reply matching MainWindow.xaml.cs
    const candidates = [LYRA, JUNO, AXEL];
    const responder = candidates[Math.floor(Math.random() * candidates.length)];
    const delay1 = window.setTimeout(() => {
      if (viewRef.current.kind !== 'chat' || viewRef.current.channel !== ch) return;
      setTypingName(responder.name);

      const delay2 = window.setTimeout(() => {
        setTypingName(null);
        if (viewRef.current.kind !== 'chat' || viewRef.current.channel !== ch) return;
        const replyText = REPLIES[Math.floor(Math.random() * REPLIES.length)];
        const replyMsg: Msg = {
          id: `${ch}-${Date.now()}-${Math.random()}`,
          who: responder,
          time: formatTimeNow(),
          text: replyText,
          isNew: true,
        };
        setChannelMsgs((prev) => ({ ...prev, [ch]: [...prev[ch], replyMsg] }));
        scrollToEnd();
      }, 1400 + Math.floor(Math.random() * 900));

      replyTimersRef.current.push(delay2);
    }, 600);

    replyTimersRef.current.push(delay1);
  };

  const handleToggleMic = () => {
    setMicOn((prev) => {
      const next = !prev;
      showToast(next ? '🎙 Microphone on' : '🔇 Microphone muted');
      return next;
    });
  };

  const header = getHeaderMeta(view);
  const isChat = view.kind === 'chat';

  return (
    <div className="lumivox-shell">
      {/* ============ Server Rail ============ */}
      <aside className="rail-bar intro-rail">
        <div className="rail-top">
          <button
            type="button"
            className={`rail-btn ${activeRail === 'RailHome' ? 'active' : ''}`}
            style={{ fontSize: 22 }}
            title="Home"
            onClick={() => handleRailClick('RailHome')}
          >
            <span className="rail-pill" />
            <span className="rail-btn-bg" style={{ background: 'var(--accent-gradient)' }} />
            <span className="rail-btn-hover" />
            <span className="rail-btn-content">✦</span>
          </button>

          <div className="rail-divider" />

          <button
            type="button"
            className={`rail-btn ${activeRail === 'RailStarlit' ? 'active' : ''}`}
            title="Starlit Collective"
            onClick={() => handleRailClick('RailStarlit')}
          >
            <span className="rail-pill" />
            <span
              className="rail-btn-bg"
              style={{ background: 'linear-gradient(135deg, #29D3C5 0%, #1B8E9A 100%)' }}
            />
            <span className="rail-btn-hover" />
            <span className="rail-btn-content">S</span>
          </button>

          <button
            type="button"
            className={`rail-btn ${activeRail === 'RailArcade' ? 'active' : ''}`}
            title="Arcade Den"
            onClick={() => handleRailClick('RailArcade')}
          >
            <span className="rail-pill" />
            <span
              className="rail-btn-bg"
              style={{ background: 'linear-gradient(135deg, #FFB45C 0%, #E5654A 100%)' }}
            />
            <span className="rail-btn-hover" />
            <span className="rail-btn-content">A</span>
          </button>

          <button
            type="button"
            className="rail-action"
            title="Create a server"
            onClick={() => handleRailClick('RailAdd')}
          >
            ＋
          </button>

          <button
            type="button"
            className={`rail-btn ${activeRail === 'RailExplore' ? 'active' : ''}`}
            style={{ fontSize: 22 }}
            title="Explore"
            onClick={() => handleRailClick('RailExplore')}
          >
            <span className="rail-pill" />
            <span className="rail-btn-bg" style={{ background: 'var(--surface)' }} />
            <span className="rail-btn-hover" />
            <span className="rail-btn-content">⌕</span>
          </button>
        </div>

        <button
          type="button"
          className={`rail-btn ${activeRail === 'RailSettings' ? 'active' : ''}`}
          style={{ fontSize: 20, marginBottom: 0 }}
          title="Settings"
          onClick={() => handleRailClick('RailSettings')}
        >
          <span className="rail-pill" />
          <span className="rail-btn-bg" style={{ background: 'var(--surface)' }} />
          <span className="rail-btn-hover" />
          <span className="rail-btn-content">⚙</span>
        </button>
      </aside>

      {/* ============ Sidebar ============ */}
      <nav className="side-panel intro-side">
        <div className="side-header">
          <span key={workspaceTitle} className="workspace-title">
            {workspaceTitle}
          </span>
          <span className="side-chevron">⌄</span>
        </div>

        <div className="side-scroll">
          <div className="section-label">YOUR CIRCLE</div>
          <NavItem
            tag="◉"
            label="Circle"
            active={activeNav === 'NavCircle'}
            onClick={() => handleNavClick('NavCircle')}
          />
          <NavItem
            tag="✉"
            label="Knocks"
            active={activeNav === 'NavKnocks'}
            onClick={() => handleNavClick('NavKnocks')}
          />
          <NavItem
            tag="⌕"
            label="Find a conversation"
            active={activeNav === 'NavFind'}
            onClick={() => handleNavClick('NavFind')}
          />

          <div className="section-label">TEXT CHANNELS</div>
          <NavItem
            tag="#"
            label="plaza"
            active={activeNav === 'ChPlaza'}
            onClick={() => handleNavClick('ChPlaza')}
          />
          <NavItem
            tag="#"
            label="beacon"
            active={activeNav === 'ChBeacon'}
            onClick={() => handleNavClick('ChBeacon')}
          />
          <NavItem
            tag="#"
            label="clip-vault"
            active={activeNav === 'ChClips'}
            onClick={() => handleNavClick('ChClips')}
          />
          <NavItem
            tag="#"
            label="static"
            active={activeNav === 'ChStatic'}
            onClick={() => handleNavClick('ChStatic')}
          />

          <div className="section-label">VOICE CHANNELS</div>
          <NavItem
            tag="◖"
            label="Starlit Lounge"
            active={activeNav === 'VcStarlit'}
            onClick={() => handleNavClick('VcStarlit')}
          />
          <NavItem
            tag="◖"
            label="Arcade Den"
            active={activeNav === 'VcArcade'}
            onClick={() => handleNavClick('VcArcade')}
          />

          <div className="section-label">YOUR SPACE</div>
          <NavItem
            tag="▦"
            label="Plugboard"
            active={activeNav === 'NavPlugboard'}
            onClick={() => handleNavClick('NavPlugboard')}
          />
          <NavItem
            tag="◈"
            label="Happenings"
            active={activeNav === 'NavHappenings'}
            onClick={() => handleNavClick('NavHappenings')}
          />
        </div>

        {/* User Bar */}
        <div className="user-bar">
          <div className="user-avatar-wrap">
            <div className="user-avatar-circle">C</div>
            <span className="user-halo" />
            <span className="user-status-dot" />
          </div>
          <div className="user-meta">
            <div className="user-name">cryp3d</div>
            <div className="user-status">Online</div>
          </div>
          <div className="user-actions">
            <button
              type="button"
              className="lv-btn ghost icon-sm"
              style={{ color: micOn ? 'var(--muted)' : 'var(--danger)' }}
              title="Mute / unmute"
              onClick={handleToggleMic}
            >
              {micOn ? '🎙' : '🔇'}
            </button>
            <button
              type="button"
              className="lv-btn ghost icon-sm"
              title="Settings"
              onClick={() => {
                setActiveRail('RailSettings');
                switchView({ kind: 'settings' });
              }}
            >
              ⚙
            </button>
          </div>
        </div>
      </nav>

      {/* ============ Main Content ============ */}
      <main className="content-grid intro-content">
        <header className="content-header">
          <div key={viewSeq} className="header-info">
            <span className="header-icon">{header.icon}</span>
            <span className="header-title">{header.title}</span>
            <span className="header-sep" />
            <span className="header-desc">{header.desc}</span>
          </div>

          <div className="header-tools">
            <button
              type="button"
              className="lv-btn ghost"
              title="Start a call"
              onClick={() => {
                setActiveNav('VcStarlit');
                switchView({ kind: 'voice', room: 'Starlit Lounge' });
              }}
            >
              ☎
            </button>
            <button
              type="button"
              className="lv-btn ghost"
              title="Notifications"
              onClick={() => showToast("🔔 You're all caught up.")}
            >
              🔔
            </button>
            <button
              type="button"
              className="lv-btn ghost"
              title="Pinned messages"
              onClick={() => showToast('📌 No pinned messages yet.')}
            >
              📌
            </button>
            <button
              type="button"
              className="lv-btn ghost"
              title="Toggle member list"
              onClick={() => setMembersOpen((v) => !v)}
            >
              👥
            </button>
            <input
              type="text"
              className="lv-input search"
              placeholder="Search…"
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Enter') showToast('⌕ Search coming soon.');
              }}
            />
          </div>

          <div className="header-border" />
        </header>

        <div ref={scrollRef} className="messages-scroll">
          <div key={viewSeq} className="messages-panel">
            {view.kind === 'chat' && (
              <>
                <div className="welcome-banner stagger-item" style={{ animationDelay: '0ms' }}>
                  <div className="welcome-title">Welcome to #{CHANNELS[view.channel].name}</div>
                  <div className="welcome-sub">
                    This is where the story starts. Say hello and introduce yourself.
                  </div>
                </div>
                <div className="date-divider stagger-item" style={{ animationDelay: '45ms' }}>
                  <div className="date-line" />
                  <span className="date-label">TODAY</span>
                  <div className="date-line" />
                </div>
                {channelMsgs[view.channel].map((m, idx) => (
                  <MessageRow
                    key={m.id}
                    msg={m}
                    delay={m.isNew ? 0 : Math.min(idx + 2, 14) * 45}
                  />
                ))}
              </>
            )}

            {view.kind === 'circle' && <CircleView showToast={showToast} />}
            {view.kind === 'knocks' && <KnocksView showToast={showToast} />}
            {view.kind === 'voice' && (
              <VoiceView
                roomName={view.room}
                showToast={showToast}
                onLeave={() => {
                  setActiveNav('ChPlaza');
                  switchView({ kind: 'chat', channel: 'plaza' });
                  showToast('You left the lounge.');
                }}
              />
            )}
            {view.kind === 'plugboard' && <PlugboardView showToast={showToast} />}
            {view.kind === 'happenings' && <HappeningsView showToast={showToast} />}
            {view.kind === 'explore' && <ExploreView showToast={showToast} />}
            {view.kind === 'settings' && <SettingsView showToast={showToast} />}
            {view.kind === 'create' && <CreateServerView showToast={showToast} />}
          </div>
        </div>

        {/* Typing indicator */}
        <div className={`typing-bar ${typingName ? 'visible' : ''}`}>
          <span className="typing-dot" />
          <span className="typing-dot" />
          <span className="typing-dot" />
          <span className="typing-text">{typingName ? `${typingName} is typing…` : ''}</span>
        </div>

        {/* Composer */}
        {isChat && (
          <div key={`composer-${view.channel}`} className="composer-bar">
            <button
              type="button"
              className="lv-btn"
              style={{ fontSize: 20, padding: '8px 12px' }}
              title="Attach"
              onClick={() => showToast('＋ File picker arrives with the backend phase.')}
            >
              ＋
            </button>
            <div className="composer-input-flex">
              <input
                type="text"
                className="lv-input composer"
                placeholder={`Message #${CHANNELS[view.channel].name}`}
                value={messageInput}
                onChange={(e) => setMessageInput(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter') {
                    e.preventDefault();
                    sendMessage();
                  }
                }}
              />
            </div>
            <div className="composer-actions">
              <button
                type="button"
                className="lv-btn ghost"
                onClick={() => showToast('＋ File picker arrives with the backend phase.')}
              >
                GIF
              </button>
              <button
                type="button"
                className="lv-btn ghost"
                style={{ fontSize: 18 }}
                onClick={() => showToast('☺ Emoji picker coming soon.')}
              >
                ☺
              </button>
              <button
                type="button"
                className="lv-btn primary"
                style={{ padding: '9px 16px', marginLeft: 6 }}
                title="Send"
                onClick={sendMessage}
              >
                ➤
              </button>
            </div>
          </div>
        )}

        {/* Toast */}
        <div className={`toast-bar ${toastVisible ? 'show' : ''}`}>{toastText}</div>
      </main>

      {/* ============ Members ============ */}
      <aside className={`members-pane intro-members ${membersOpen ? '' : 'closed'}`}>
        <div className="members-scroll">
          <div className="members-heading stagger-item" style={{ animationDelay: '0ms' }}>
            MEMBERS — 8
          </div>
          <div className="members-sub stagger-item" style={{ animationDelay: '35ms' }}>
            ONLINE — 4
          </div>
          {ONLINE_MEMBERS.map((m, i) => (
            <MemberRow
              key={m.name}
              person={m}
              online
              delay={Math.min(i + 2, 14) * 35}
              onClick={() => showToast(`${m.name} — profile cards are next on the list.`)}
            />
          ))}

          <div className="members-sub offline stagger-item" style={{ animationDelay: '210ms' }}>
            OFFLINE — 4
          </div>
          {OFFLINE_MEMBERS.map((m, i) => (
            <MemberRow
              key={m.name}
              person={m}
              online={false}
              delay={Math.min(i + 7, 14) * 35}
              onClick={() => showToast(`${m.name} — profile cards are next on the list.`)}
            />
          ))}
        </div>
      </aside>
    </div>
  );
}

const NavItem: React.FC<{
  tag: string;
  label: string;
  active: boolean;
  onClick: () => void;
}> = ({ tag, label, active, onClick }) => (
  <button type="button" className={`nav-item ${active ? 'active' : ''}`} onClick={onClick}>
    <span className="nav-item-sel" />
    <span className="nav-item-hover" />
    <span className="nav-item-bar" />
    <span className="nav-item-inner">
      <span className="nav-item-tag">{tag}</span>
      <span>{label}</span>
    </span>
  </button>
);

const MessageRow: React.FC<{ msg: Msg; delay: number }> = ({ msg, delay }) => {
  const animClass = msg.isNew
    ? msg.who.name === ME.name
      ? 'enter-right'
      : 'enter-left'
    : 'stagger-item';

  return (
    <div className={`message-row ${animClass}`} style={{ animationDelay: `${delay}ms` }}>
      <div className="message-avatar-col">
        <Avatar person={msg.who} size={38} />
      </div>
      <div className="message-body-col">
        <div className="message-head">
          <span className="message-author" style={{ color: shadeHex(msg.who.hex, 0.25) }}>
            {msg.who.name}
          </span>
          <span className="message-time">{msg.time}</span>
        </div>
        <div className="message-text">{msg.text}</div>
      </div>
    </div>
  );
};

const MemberRow: React.FC<{
  person: Person;
  online: boolean;
  delay: number;
  onClick: () => void;
}> = ({ person, online, delay, onClick }) => (
  <div
    className={`member-row stagger-item ${online ? '' : 'offline'}`}
    style={{ animationDelay: `${delay}ms` }}
    onClick={onClick}
  >
    <Avatar person={person} size={32} online={online} />
    <div className="member-info">
      <div className={`member-name ${online ? 'online' : 'offline'}`}>{person.name}</div>
      {online && person.status && <div className="member-status">{person.status}</div>}
    </div>
  </div>
);

export default App;
