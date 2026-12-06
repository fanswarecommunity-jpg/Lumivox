export interface Person {
  name: string;
  hex: string;
  status?: string;
}

export interface Msg {
  id: string;
  who: Person;
  time: string;
  text: string;
  isNew?: boolean;
}

export type ChannelKey = 'plaza' | 'beacon' | 'clips' | 'static';

export interface ChannelData {
  name: string;
  desc: string;
  msgs: Msg[];
}

export const ME: Person = { name: 'Alex', hex: '#8B5CFF', status: 'Exploring Lumivox' };
export const LYRA: Person = { name: 'Lyra', hex: '#29D3C5', status: 'Mixing a playlist' };
export const JUNO: Person = { name: 'Juno', hex: '#FFB45C', status: 'Building a new loadout' };
export const AXEL: Person = { name: 'Axel', hex: '#B084FF', status: 'In Arcade Den' };
export const SAGE: Person = { name: 'Sage', hex: '#7FA6FF', status: '' };
export const ECHO: Person = { name: 'Echo', hex: '#FF7FB0', status: '' };
export const KIRO: Person = { name: 'Kiro', hex: '#6FE0A0', status: '' };
export const EMBER: Person = { name: 'Ember', hex: '#FF8A5C', status: '' };

export const ONLINE_MEMBERS: Person[] = [ME, LYRA, JUNO, AXEL];
export const OFFLINE_MEMBERS: Person[] = [SAGE, ECHO, KIRO, EMBER];
export const CIRCLE_ONLINE: Person[] = [LYRA, JUNO, AXEL];
export const CIRCLE_OFFLINE: Person[] = [SAGE, ECHO, KIRO, EMBER];

export const CHANNELS: Record<ChannelKey, ChannelData> = {
  plaza: {
    name: 'plaza',
    desc: "The Collective's living room — drop in, say hi.",
    msgs: [
      { id: 'plaza-1', who: LYRA, time: '10:42 AM', text: 'Hey everyone, welcome to the Collective! 👋' },
      { id: 'plaza-2', who: JUNO, time: '10:45 AM', text: 'Anyone up for a round later? I opened a new voice room.' },
      { id: 'plaza-3', who: ME, time: '11:02 AM', text: "Sounds good, I'll be around. 🔥" },
    ],
  },
  beacon: {
    name: 'beacon',
    desc: 'Official news and updates from the crew.',
    msgs: [
      { id: 'beacon-1', who: AXEL, time: '9:00 AM', text: '📣 Friday Night Showdown is on! Check Happenings for details.' },
      { id: 'beacon-2', who: LYRA, time: '9:20 AM', text: 'New roles are live — grab yours in the Plugboard.' },
    ],
  },
  clips: {
    name: 'clip-vault',
    desc: 'Best clips, edits and screenshots.',
    msgs: [
      { id: 'clips-1', who: JUNO, time: '8:12 PM', text: 'Just dropped my newest edit 🎬 sync is clean this time.' },
      { id: 'clips-2', who: EMBER, time: '8:15 PM', text: 'That transition at 0:07 is insane.' },
    ],
  },
  static: {
    name: 'static',
    desc: 'Off-topic noise. Anything goes (be kind).',
    msgs: [
      { id: 'static-1', who: ECHO, time: '1:03 PM', text: 'Unpopular opinion: pineapple on pizza is elite.' },
      { id: 'static-2', who: AXEL, time: '1:05 PM', text: 'Blocked. Reported. Deleted. 😂' },
    ],
  },
};

export const REPLIES: string[] = [
  'Haha, love that 😄',
  'Wait, really? Tell me more.',
  "I'm in. Give me five minutes.",
  'Okay that is actually a great idea ✨',
  "Let's gooo 🚀",
  "Noted, I'll bring snacks.",
  "Can't argue with that.",
];

export const KNOCK_ITEMS: { person: Person; note: string }[] = [
  { person: ECHO, note: 'Wants to join your next game night' },
  { person: KIRO, note: 'Saw your clip in clip-vault' },
  { person: EMBER, note: 'Mutual friend: Lyra' },
];

export interface PlugboardApp {
  glyph: string;
  name: string;
  desc: string;
  a: string;
  b: string;
  on: boolean;
}

export const PLUGBOARD_APPS: PlugboardApp[] = [
  { glyph: '📣', name: 'Beacon Bot', desc: 'Scheduled announcements and reminders.', a: '#8B5CFF', b: '#4F7CFF', on: true },
  { glyph: '🎵', name: 'Soundwave', desc: 'Queue music inside voice lounges.', a: '#29D3C5', b: '#1B8E9A', on: true },
  { glyph: '🛡', name: 'Guardian', desc: 'Auto-moderation and spam shield.', a: '#FF5C7A', b: '#C2375A', on: true },
  { glyph: '📊', name: 'Pixel Poll', desc: 'Quick polls and community votes.', a: '#FFB45C', b: '#E5654A', on: false },
  { glyph: '🔗', name: 'Relay', desc: 'Webhooks to connect outside services.', a: '#6FE0A0', b: '#2FA56C', on: false },
];

export interface HappeningEvent {
  mon: string;
  day: string;
  title: string;
  desc: string;
}

export const HAPPENING_EVENTS: HappeningEvent[] = [
  { mon: 'DEC', day: '12', title: 'Friday Night Showdown', desc: 'Bracket-style duels • 8:00 PM • Arcade Den' },
  { mon: 'DEC', day: '15', title: 'Clip Critique Hour', desc: 'Bring an edit, get kind feedback • 6:30 PM • clip-vault' },
  { mon: 'DEC', day: '20', title: 'Starlit Listening Party', desc: 'Everyone adds one track • 9:00 PM • Starlit Lounge' },
];

export interface ExploreCommunity {
  glyph: string;
  name: string;
  desc: string;
  a: string;
  b: string;
}

export const EXPLORE_COMMUNITIES: ExploreCommunity[] = [
  { glyph: '🍎', name: 'Pixel Orchard', desc: 'Cozy pixel-art makers • 2.4k online', a: '#6FE0A0', b: '#2FA56C' },
  { glyph: '📻', name: 'Night Owls Radio', desc: 'Late-night talk and lo-fi • 1.1k online', a: '#8B5CFF', b: '#4F7CFF' },
  { glyph: '🌆', name: 'Synthwave Café', desc: 'Retro beats and neon vibes • 860 online', a: '#FF7FB0', b: '#C2375A' },
  { glyph: '⚡', name: 'Speedrun Harbor', desc: 'Routes, splits and world records • 3.2k online', a: '#FFB45C', b: '#E5654A' },
  { glyph: '📚', name: 'Study Lagoon', desc: 'Focus rooms and quiet company • 5.0k online', a: '#29D3C5', b: '#1B8E9A' },
  { glyph: '🎮', name: 'Retro Relay', desc: 'Classic games, modern friends • 970 online', a: '#B084FF', b: '#6B45D6' },
];

export interface SettingTile {
  glyph: string;
  name: string;
  desc: string;
}

export const SETTING_TILES: SettingTile[] = [
  { glyph: '👤', name: 'My account', desc: 'Name, email and sign-in' },
  { glyph: '🎨', name: 'Appearance', desc: 'Themes and density' },
  { glyph: '🔒', name: 'Privacy & safety', desc: 'Who can reach you' },
  { glyph: '🧩', name: 'Connected apps', desc: 'Authorized integrations' },
  { glyph: '🎙', name: 'Voice & video', desc: 'Devices and quality' },
  { glyph: '🔔', name: 'Notifications', desc: 'Pings and sounds' },
  { glyph: '⌨', name: 'Keybinds', desc: 'Shortcuts your way' },
  { glyph: '🌐', name: 'Language', desc: 'Region and time' },
  { glyph: '♿', name: 'Accessibility', desc: 'Motion and contrast' },
  { glyph: '🛠', name: 'Advanced', desc: 'Developer options' },
];

export function shadeHex(hex: string, factor: number): string {
  const clean = hex.replace('#', '');
  const full = clean.length === 8 ? clean.slice(2) : clean;
  const r = parseInt(full.slice(0, 2), 16);
  const g = parseInt(full.slice(2, 4), 16);
  const b = parseInt(full.slice(4, 6), 16);
  const clamp = (v: number) => Math.max(0, Math.min(255, Math.round(factor < 0 ? v * (1 + factor) : v + (255 - v) * factor)));
  return `rgb(${clamp(r)}, ${clamp(g)}, ${clamp(b)})`;
}

export function hexToRgba(hex: string, alpha: number): string {
  const clean = hex.replace('#', '');
  const full = clean.length === 8 ? clean.slice(2) : clean;
  const r = parseInt(full.slice(0, 2), 16);
  const g = parseInt(full.slice(2, 4), 16);
  const b = parseInt(full.slice(4, 6), 16);
  return `rgba(${r}, ${g}, ${b}, ${alpha})`;
}

export function formatTimeNow(): string {
  return new Date().toLocaleTimeString('en-US', {
    hour: 'numeric',
    minute: '2-digit',
    hour12: true,
  });
}
