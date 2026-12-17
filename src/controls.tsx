import {
  Bluetooth,
  ChevronRight,
  CircleUserRound,
  Eclipse,
  Moon,
  Music2,
  Pause,
  Play,
  Radio,
  Settings,
  SkipBack,
  SkipForward,
  Sun,
  Volume1,
  Volume2,
  VolumeX,
  Wifi,
  WifiOff,
  type LucideIcon,
} from 'lucide-react'
import { host, type System } from './system'

export function Switch({
  label,
  checked,
  toggle,
}: {
  label: string
  checked: boolean
  toggle: () => void
}) {
  return (
    <button className="switch" role="switch" aria-label={label} aria-checked={checked} onClick={toggle}>
      <span />
    </button>
  )
}
export function Battery({ level, charging }: { level: number; charging: boolean }) {
  return (
    <svg width="27" height="15" viewBox="0 0 28 15" fill="currentColor" aria-hidden>
      <rect
        x=".8"
        y="1"
        width="23.5"
        height="13"
        rx="3.3"
        fill="none"
        stroke="currentColor"
        opacity=".65"
        strokeWidth="1.3"
      />
      <path d="M26 5.1q3 2.4 0 4.8Z" opacity=".7" />
      <rect
        x="2.5"
        y="2.7"
        width={Math.max(0, (20 * level) / 100)}
        height="9.6"
        rx="1.6"
        fill={charging ? '#23bc59' : level < 20 ? '#ec4545' : undefined}
      />
      {charging && <path fill="white" d="m14 1-6 7h4l-1 6 6-8h-4z" />}
    </svg>
  )
}
export function ControlGlyph() {
  return (
    <svg width="19" height="19" viewBox="0 0 20 20" fill="currentColor" aria-hidden>
      <path
        fillRule="evenodd"
        d="M4.5 2h11a3.5 3.5 0 0 1 0 7h-11a3.5 3.5 0 0 1 0-7M4.6 3.5a2 2 0 1 0 .01 4 2 2 0 0 0-.01-4M4.5 11h11a3.5 3.5 0 0 1 0 7h-11a3.5 3.5 0 0 1 0-7m11 1.5a2 2 0 1 0 .01 4 2 2 0 0 0-.01-4"
      />
    </svg>
  )
}

export function SoundIcon({ system, size = 18 }: { system: System; size?: number }) {
  const { mute, volume } = system.state
  const Icon = mute || !volume ? VolumeX : volume < 40 ? Volume1 : Volume2
  return <Icon size={size} />
}

export type Props = { system: System; run: (action: string) => void }
export function Slider({ system, run, sound = false }: Props & { sound?: boolean }) {
  const s = system.state
  const percent = sound ? s.volume : s.brightness
  const settings = sound ? 'soundSettings' : 'displaySettings'
  const label = sound ? 'Sound' : 'Display'
  return (
    <div className="tile slider">
      <div className="flex items-center justify-between">
        <button
          className="font-semibold flex gap-0.5 items-center group"
          onClick={() => run(settings)}
          title={label + ' settings'}
        >
          {label}
          <ChevronRight size={13} className="opacity-0 group-hover:opacity-60" />
        </button>
        <span className="secondary text-xs tabular-nums">
          {percent < 0 ? '' : sound && s.mute ? 'Muted' : percent + '%'}
        </span>
      </div>
      {percent < 0 ? (
        <button className="link" onClick={() => run(settings)}>
          Open {label.toLowerCase()} settings…
        </button>
      ) : (
        <div className="range">
          <button
            title={sound ? (s.mute ? 'Unmute' : 'Mute') : 'Display settings'}
            onClick={() => (sound ? system.change('mute') : run(settings))}
          >
            {sound ? <SoundIcon system={system} size={16} /> : <Sun size={16} />}
          </button>
          <input
            type="range"
            min="0"
            max="100"
            aria-label={label}
            value={sound && s.mute ? 0 : percent}
            onChange={(e) => system.change(sound ? 'volume' : 'brightness', Number(e.target.value))}
          />
        </div>
      )}
    </div>
  )
}

export function Media({ system }: { system: System }) {
  const { title, artist, playing, art } = system.state
  return (
    <div className="tile media flex items-center gap-3">
      <div
        className={'album ' + (host ? 'native-art' : '')}
        style={art ? { backgroundImage: 'url(' + art + ')' } : {}}
      >
        {host && !art && <Music2 size={22} />}
      </div>
      <div className="min-w-0 flex-1">
        <div className="font-semibold truncate" title={title}>
          {title || 'Not Playing'}
        </div>
        {artist && (
          <div className="secondary text-xs truncate mt-0.5" title={artist}>
            {artist}
          </div>
        )}
      </div>
      <div className="flex items-center">
        <button aria-label="Previous track" onClick={() => system.change('previous')}>
          <SkipBack size={17} fill="currentColor" />
        </button>
        <button aria-label={playing ? 'Pause' : 'Play'} onClick={() => system.change('play')}>
          {playing ? <Pause size={20} fill="currentColor" /> : <Play size={20} fill="currentColor" />}
        </button>
        <button aria-label="Next track" onClick={() => system.change('next')}>
          <SkipForward size={17} fill="currentColor" />
        </button>
      </div>
    </div>
  )
}

type ControlProps = Props & { dark: boolean; focus: string }
export function Controls({ system, run, dark, focus }: ControlProps) {
  const s = system.state
  function connection(
    key: 'wifi' | 'bluetooth' | 'share',
    label: string,
    sub: string,
    Icon: LucideIcon,
  ) {
    const active = key === 'share' ? false : s[key]
    return (
      <div className="connection">
        <button
          className={'bubble ' + (active ? 'bg-[#007aff] text-white' : '')}
          title={
            key === 'share' || active === null
              ? label + ' settings'
              : 'Turn ' + label + (active ? ' off' : ' on')
          }
          onClick={() => (key === 'share' ? run('shareSettings') : system.change(key))}
        >
          <Icon size={19} strokeWidth={2.25} />
        </button>
        <button
          className="min-w-0 flex-1 text-left flex items-center justify-between gap-1"
          onClick={() => run(key)}
        >
          <span className="truncate">
            <span className="block font-semibold truncate">{label}</span>
            <span className="block text-xs secondary truncate">{sub}</span>
          </span>
          <ChevronRight size={14} className="shrink-0 opacity-45" />
        </button>
      </div>
    )
  }
  return (
    <>
      <div className="flex items-center justify-between cc-heading">
        <h2>Control Center</h2>
        <button className="icon" aria-label="Menu bar settings" onClick={() => run('preferences')}>
          <Settings size={18} />
        </button>
      </div>
      <div className="grid grid-cols-2 gap-[10px]">
        <div className="tile radios">
          {connection(
            'wifi',
            'Wi-Fi',
            s.wifi === null ? 'Settings' : s.wifi ? s.network || 'On' : 'Off',
            s.wifi === false ? WifiOff : Wifi,
          )}
          {connection(
            'bluetooth',
            'Bluetooth',
            s.bluetooth === null ? 'Settings' : s.bluetooth ? 'On' : 'Off',
            Bluetooth,
          )}
          {connection('share', 'Sharing', 'Nearby devices', Radio)}
        </div>
        <div className="grid grid-rows-[1fr_1.24fr] gap-[10px]">
          <div className="tile flex items-center px-3 gap-2.5">
            <button
              className={
                'bubble ' + (focus ? 'bg-violet-500 text-white' : 'text-violet-600 bg-violet-500/15')
              }
              title={focus ? 'End Focus' : 'Start Focus'}
              onClick={() => run('toggleFocus')}
            >
              <Moon size={18} fill="currentColor" />
            </button>
            <button
              className="flex items-center justify-between text-left flex-1"
              onClick={() => run('focus')}
            >
              <span>
                <strong className="block font-semibold">Focus</strong>
                <span className="block text-xs secondary tabular-nums">{focus || 'Off'}</span>
              </span>
              <ChevronRight size={14} className="opacity-45" />
            </button>
          </div>
          <div className="grid grid-cols-2 gap-[10px]">
            <button className="tile small-tile" aria-pressed={dark} onClick={() => run('dark')}>
              <Eclipse size={23} />
              <span>
                Dark
                <br />
                Mode
              </span>
            </button>
            <button className="tile small-tile" onClick={() => run('cast')}>
              <svg
                width="26"
                height="23"
                viewBox="0 0 26 23"
                fill="none"
                stroke="currentColor"
                strokeWidth="1.8"
              >
                <rect x="2" y="8" width="17" height="13" rx="2.2" />
                <path d="M7 8V4.5A2.5 2.5 0 0 1 9.5 2H22a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2h-3" />
              </svg>
              <span>
                Screen
                <br />
                Mirroring
              </span>
            </button>
          </div>
        </div>
      </div>
      <Slider system={system} run={run} />
      <Slider system={system} run={run} sound />
      <Media system={system} />
    </>
  )
}

export function AppDetails({ app }: { app: string }) {
  return (
    <div className="p-3 text-center">
      <CircleUserRound size={36} className="mx-auto mb-2" />
      <h2>{app}</h2>
      <p className="secondary mt-1">Active Windows application</p>
    </div>
  )
}
