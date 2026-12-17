import { useEffect, useState } from 'react'

export interface Item {
  id: number
  name: string
}
export type Network = {
  name: string
  signal: number
  secure: boolean
  connected: boolean
  saved: boolean
}
export type Peripheral = { name: string; connected: boolean; paired: boolean }
export interface State {
  app: string
  windows: Item[]
  apps: Item[]
  battery: number
  charging: boolean
  wifi: boolean | null
  network: string
  bluetooth: boolean | null
  networks: Network[]
  peripherals: Peripheral[]
  wifiScanning: boolean
  btScanning: boolean
  wifiIssue: string
  btIssue: string
  hotspot: boolean | null
  hotspotBusy: boolean
  clients: number
  volume: number
  mute: boolean
  brightness: number
  title: string
  artist: string
  playing: boolean
  art: string
  startup: boolean
}

type Message = Partial<State> & { kind: string; message?: string }
interface Bridge {
  postMessage(data: object): void
  addEventListener(type: 'message', fn: (e: MessageEvent<Message>) => void): void
  removeEventListener(type: 'message', fn: (e: MessageEvent<Message>) => void): void
}
export const host = (window as Window & { chrome?: { webview?: Bridge } }).chrome?.webview
export function send(action: string, value: string | number = '') {
  host?.postMessage({ action, value: String(value) })
}

const initial: State = {
  app: 'Explorer',
  windows: [],
  apps: [],
  battery: -1,
  charging: false,
  wifi: null,
  network: '',
  bluetooth: null,
  networks: [],
  peripherals: [],
  wifiScanning: false,
  btScanning: false,
  wifiIssue: '',
  btIssue: '',
  hotspot: null,
  hotspotBusy: false,
  clients: 0,
  volume: -1,
  mute: false,
  brightness: -1,
  title: '',
  artist: '',
  art: '',
  playing: false,
  startup: false,
}

const tracks = [
  ['Daybreak', 'Alpine Sounds', 220],
  ['Blue Hour', 'Alpine Sounds', 164.81],
  ['Still Water', 'Alpine Sounds', 196],
] as const

// Local preview audio. The Windows app exclusively controls the current media session.
let audio: AudioContext | undefined
let gain: GainNode | undefined
let beat: number | undefined
let track = 0
function soundtrack(state: State) {
  if (beat) clearInterval(beat)
  if (!state.playing) {
    void audio?.suspend()
    return
  }
  const ctx = (audio ??= new AudioContext())
  void ctx.resume()
  if (!gain) {
    gain = ctx.createGain()
    gain.connect(ctx.destination)
  }
  const out = gain
  out.gain.value = state.mute ? 0 : state.volume * 0.0015
  let n = 0
  function note() {
    const freq =
      tracks[track][2] * 2 ** ([0, 7, 12, 16, 14, 7, 4, 12, -3, 4, 9, 12, 7, 2, 4, 7][n++ % 16] / 12)
    const osc = ctx.createOscillator(),
      env = ctx.createGain(),
      t = ctx.currentTime
    osc.frequency.value = freq
    env.gain.setValueAtTime(0, t)
    env.gain.linearRampToValueAtTime(0.5, t + 0.09)
    env.gain.exponentialRampToValueAtTime(0.0001, t + 2.8)
    osc.connect(env).connect(out)
    osc.start(t)
    osc.stop(t + 3)
  }
  note()
  beat = window.setInterval(note, 460)
}

const preview: State = {
  ...initial,
  battery: 86,
  wifi: true,
  network: 'Home Wi-Fi',
  hotspot: false,
  networks: [
    { name: 'Home Wi-Fi', signal: 96, secure: true, connected: true, saved: true },
    { name: 'Studio 5G', signal: 84, secure: true, connected: false, saved: true },
    { name: 'Guest Wi-Fi', signal: 63, secure: false, connected: false, saved: false },
    { name: 'North Loft', signal: 42, secure: true, connected: false, saved: false },
  ],
  peripherals: [
    { name: 'Studio Headphones', connected: true, paired: true },
    { name: 'Bluetooth Mouse', connected: true, paired: true },
    { name: 'Wireless Keyboard', connected: false, paired: true },
    { name: 'Living Room Speaker', connected: false, paired: false },
    { name: 'Pixel Buds', connected: false, paired: false },
  ],
  bluetooth: true,
  volume: 48,
  brightness: 76,
  title: tracks[0][0],
  artist: tracks[0][1],
}

export function useSystem(onEvent: (e: Message) => void) {
  const [state, set] = useState(host ? initial : preview)
  useEffect(() => {
    const receive = (e: MessageEvent<Message>) => {
      const { kind, ...data } = e.data
      if (kind === 'status') set((s) => ({ ...s, ...data }))
      else onEvent(e.data)
    }
    host?.addEventListener('message', receive)
    send('ready')
    return () => host?.removeEventListener('message', receive)
  }, [onEvent])

  function change(action: string, value?: number) {
    const next = { ...state }
    switch (action) {
      case 'hotspot':
        if (next.hotspot === null || next.hotspotBusy) return
        if (host) {
          set((s) => ({ ...s, hotspotBusy: true }))
          send('hotspot', next.hotspot ? 'off' : 'on')
          return
        }
        next.hotspot = !next.hotspot
        break
      case 'wifi':
      case 'bluetooth':
        if (next[action] === null) {
          send(action + 'Settings')
          return
        }
        next[action] = !next[action]
        break
      case 'mute':
        next.mute = !next.mute
        break
      case 'volume':
        next.volume = Number(value)
        next.mute = false
        break
      case 'brightness':
        next.brightness = Number(value)
        break
      case 'startup':
        next.startup = !next.startup
        break
      case 'play':
        next.playing = !next.playing
        break
      case 'previous':
      case 'next': {
        if (host) break
        track = (track + (action === 'next' ? 1 : tracks.length - 1)) % tracks.length
        next.title = tracks[track][0]
        next.artist = tracks[track][1]
        break
      }
    }
    set(next)
    if (host) send(action, value)
    else if (['play', 'previous', 'next'].includes(action)) soundtrack(next)
    else if (gain) gain.gain.value = next.mute ? 0 : next.volume * 0.0015
  }
  return { state, change }
}
export type System = ReturnType<typeof useSystem>
