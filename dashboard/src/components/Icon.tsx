/** Stroke icons on a 24 by 24 grid. Each entry is one path. */
const PATHS = {
  home: 'M3 11l9-8 9 8M5 9.5V21h14V9.5',
  run: 'M4 4h16v16H4zM10 8.5l5.5 3.5-5.5 3.5z',
  plus: 'M12 5v14M5 12h14',
  compare: 'M7 4v16M17 4v16M3 8l4-4 4 4M13 16l4 4 4-4',
  flag: 'M5 21V4M5 4h13l-3 4 3 4H5',
  model: 'M12 3l8 4.5v9L12 21l-8-4.5v-9zM12 12l8-4.5M12 12v9M12 12L4 7.5',
  scale: 'M12 4v16M7 20h10M5 7h14M5 7l-3 7h6zM19 7l-3 7h6z',
  sliders: 'M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1M15 4v4M9 10v4M17 16v4',
  book: 'M5 4h11a3 3 0 013 3v13H8a3 3 0 01-3-3zM5 17a3 3 0 013-3h11',
  box: 'M4 8l8-4 8 4v8l-8 4-8-4zM4 8l8 4 8-4M12 12v8',
  server: 'M4 4h16v7H4zM4 13h16v7H4zM8 7.5h.01M8 16.5h.01',
  star: 'M12 4l2.4 5 5.6.8-4 3.9.9 5.5-4.9-2.6-4.9 2.6.9-5.5-4-3.9 5.6-.8z',
  gauge: 'M4 18a9 9 0 1116 0M12 15l4-5',
  coins: 'M12 6c4 0 7-1 7-2.500S16 1 12 1 5 2 5 3.500 8 6 12 6zM5 3.500V12c0 1.500 3 2.500 7 2.500s7-1 7-2.500V3.500M5 12v7c0 1.500 3 2.500 7 2.500s7-1 7-2.500v-7',
  alert: 'M12 4l9 16H3zM12 10v4M12 17h.01',
  search: 'M11 4a7 7 0 100 14 7 7 0 000-14zM16 16l5 5',
  history: 'M4 12a8 8 0 108-8 8 8 0 00-7 4M4 4v4h4M12 8v4l3 2',
  api: 'M8 6l-5 6 5 6M16 6l5 6-5 6M13 5l-2 14',
  plug: 'M9 3v5M15 3v5M6 8h12v3a6 6 0 01-12 0zM12 17v4',
  gear: 'M12 9a3 3 0 100 6 3 3 0 000-6zM12 3v3M12 18v3M3 12h3M18 12h3M5.600 5.600l2.100 2.100M16.300 16.300l2.100 2.100M5.600 18.400l2.100-2.100M16.300 7.700l2.100-2.100',
  info: 'M12 3a9 9 0 100 18 9 9 0 000-18zM12 11v5M12 8h.01',
  building: 'M5 21V3h14v18M3 21h18M9 7h.01M15 7h.01M9 11h.01M15 11h.01M10 21v-5h4v5',
  users: 'M9 5a3.500 3.500 0 100 7 3.500 3.500 0 000-7zM2.500 20a6.500 6.500 0 0113 0M16 5.500a3.500 3.500 0 010 6.500M18 14.500a6 6 0 013.500 5.500',
  key: 'M8 11a4.500 4.500 0 100 9 4.500 4.500 0 000-9zM11 12.500L20 3.500M16 7.500l3 3',
  shield: 'M12 3l8 3v6c0 5-3.500 8-8 9-4.500-1-8-4-8-9V6zM8.500 12l2.500 2.500 4.500-5',
  menu: 'M4 6h16M4 12h16M4 18h16',
  sun: 'M12 8a4 4 0 100 8 4 4 0 000-8zM12 2v2M12 20v2M2 12h2M20 12h2M5 5l1.500 1.500M17.500 17.500L19 19M5 19l1.500-1.500M17.500 6.500L19 5',
  moon: 'M20 14A8 8 0 1110 4a6.500 6.500 0 0010 10z',
  logout: 'M10 4H5v16h5M15 8l4 4-4 4M19 12H9',
  github: 'M9 19c-4 1.500-4-2-6-2.500M15 21v-3.500c0-1 .1-1.400-.5-2 2.800-.3 5.500-1.400 5.500-6a4.600 4.600 0 00-1.300-3.200 4.200 4.200 0 00-.1-3.200s-1.100-.3-3.500 1.300a12 12 0 00-6.200 0C6.500 2.800 5.400 3.100 5.400 3.100a4.200 4.200 0 00-.1 3.200A4.600 4.600 0 004 9.500c0 4.600 2.700 5.700 5.500 6-.6.6-.6 1.200-.5 2V21',
  discord: 'M8.500 5.500C7 5.800 5.700 6.300 4.700 7 2.900 10 2.200 13.500 2.500 17c1.600 1.200 3.300 2 5 2.400l1.200-2M15.500 5.500c1.500.3 2.800.8 3.800 1.500 1.800 3 2.500 6.500 2.200 10-1.600 1.200-3.300 2-5 2.400l-1.200-2M8.500 5.500l.7 1.300a15 15 0 015.600 0l.7-1.300M7 16.800c3.200 1.400 6.800 1.400 10 0M9 11a1.300 1.500 0 100 3 1.300 1.500 0 000-3zM15 11a1.300 1.500 0 100 3 1.300 1.500 0 000-3z',
  refresh: 'M20 5v5h-5M4 19v-5h5M19 10a7.500 7.500 0 00-13-2.500M5 14a7.500 7.500 0 0013 2.500',
  copy: 'M9 9h11v11H9zM5 15H4V4h11v1',
  check: 'M5 12.500l4.500 4.500L19 7',
  close: 'M6 6l12 12M18 6L6 18',
  more: 'M12 4.5v.9M12 11.6v.9M12 18.6v.9',
  columns: 'M4 4h16v16H4zM9.300 4v16M14.700 4v16',
  first: 'M18 6l-6 6 6 6M7 6v12',
  prev: 'M15 6l-6 6 6 6',
  next: 'M9 6l6 6-6 6',
  last: 'M6 6l6 6-6 6M17 6v12',
  down: 'M6 9l6 6 6-6',
  up: 'M6 15l6-6 6 6',
  trash: 'M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13M10 11v5M14 11v5',
  edit: 'M4 20l1-4L16 5l3 3L8 19zM14 7l3 3',
  file: 'M6 3h8l4 4v14H6zM14 3v4h4',
  tool: 'M14.500 6a4 4 0 015-1l-2.500 2.500 1.500 1.500L21 6.500a4 4 0 01-5.500 4.700L7 19.700a1.900 1.900 0 01-2.700-2.700l8.500-8.500A4 4 0 0114.500 6z',
  pause: 'M8 5v14M16 5v14',
  play: 'M7 4.500l12 7.500-12 7.500z',
  stop: 'M6 6h12v12H6z',
  download: 'M12 4v11M7 11l5 5 5-5M5 20h14',
  upload: 'M12 16V5M7 9l5-5 5 5M5 20h14',
  eye: 'M2.500 12S6 5.500 12 5.500 21.500 12 21.500 12 18 18.500 12 18.500 2.500 12 2.500 12zM12 9.500a2.500 2.500 0 100 5 2.500 2.500 0 000-5z',
  wand: 'M5 19L15 9M14 4v3M12.500 5.500h3M19 9v3M17.500 10.500h3M18 3v2',
  pin: 'M9 4h6l-1 6 3 3H7l3-3zM12 13v7',
  clock: 'M12 3a9 9 0 100 18 9 9 0 000-18zM12 7v5l3.500 2',
  external: 'M14 4h6v6M20 4l-9 9M18 14v6H4V6h6',
  table: 'M4 5h16v14H4zM4 10h16M4 14.500h16M10 5v14',
  dot: 'M12 9.500a2.500 2.500 0 100 5 2.500 2.500 0 000-5z',
  minus: 'M6 12h12',
} as const;

export type IconName = keyof typeof PATHS;

/** Icons that point along the reading direction. They flip in right-to-left languages. */
const DIRECTIONAL: ReadonlySet<IconName> = new Set<IconName>(['first', 'prev', 'next', 'last', 'logout']);

/** Decorative: the control around it carries the accessible name. */
export default function Icon({ name, size = 16 }: { name: IconName; size?: number }) {
  return (
    <svg className={DIRECTIONAL.has(name) ? 'icon icon-directional' : 'icon'} width={size} height={size} viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path d={PATHS[name]} />
    </svg>
  );
}
