import {
  useCallback,
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  type CSSProperties,
  type ReactNode,
} from 'react'
import { createRoot } from 'react-dom/client'
import {
  ArrowLeft,
  Download,
  Eclipse,
  Folder,
  Monitor,
  PanelsTopLeft,
  Settings,
  Sun,
  Bluetooth,
  ChevronLeft,
  ChevronRight,
  CirclePlay,
  Moon,
  Search,
  Wifi,
  WifiOff,
  X,
} from 'lucide-react'
import { host, send, useSystem } from './system'
import { getMenus, type Menu, type Row } from './menus'
import {
  AppDetails,
  Battery,
  Controls,
  ControlGlyph,
  Media,
  Slider,
  SoundIcon,
  Switch,
} from './controls'
import {
  AppearanceSettings,
  initialAppearance,
  initialLayout,
  labelFor,
  LayoutEditor,
  move,
  useBarDrag,
  zoneOf,
  zones,
} from './layout'
import './style.css'

const defaults = {
  dark: false,
  seconds: false,
  hour24: false,
  date: true,
  percent: true,
  music: true,
  sound: true,
  bluetooth: false,
}
type Option = keyof typeof defaults
const labels: Record<Option, string> = {
  dark: 'Dark menu bar',
  hour24: '24-hour clock',
  seconds: 'Show seconds',
  date: 'Show date',
  percent: 'Battery percentage',
  music: 'Now Playing',
  sound: 'Sound',
  bluetooth: 'Bluetooth',
}
const stored = { ...defaults, ...JSON.parse(localStorage.getItem('preferences') || '{}') }
const days = ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa']
function Calendar({ now, run }: { now: Date; run: (a: string) => void }) {
  const [month, setMonth] = useState(new Date(now.getFullYear(), now.getMonth(), 1))
  const move = (n: number) => setMonth(new Date(month.getFullYear(), month.getMonth() + n, 1))
  return (
    <>
      <div className="flex justify-between items-center mb-2">
        <h2>{month.toLocaleDateString('en-US', { month: 'long', year: 'numeric' })}</h2>
        <button aria-label="Previous month" className="icon ml-auto" onClick={() => move(-1)}>
          <ChevronLeft size={17} />
        </button>
        <button aria-label="Next month" className="icon" onClick={() => move(1)}>
          <ChevronRight size={17} />
        </button>
      </div>
      <div className="calendar grid grid-cols-7">
        {days.map((d) => (
          <span className="secondary text-xs" key={d}>
            {d}
          </span>
        ))}
        {Array.from({ length: 42 }, (_, i) => {
          const date = new Date(month.getFullYear(), month.getMonth(), i + 1 - month.getDay())
          return (
            <span
              key={i}
              className={
                date.toDateString() === now.toDateString()
                  ? 'today'
                  : date.getMonth() === month.getMonth()
                    ? 'opacity-35'
                    : ''
              }
            >
              {date.getDate()}
            </span>
          )
        })}
      </div>
      <hr />
      <div className="flex items-center justify-between">
        <button
          className="link"
          onClick={() => setMonth(new Date(now.getFullYear(), now.getMonth(), 1))}
        >
          Today
        </button>
        <button className="link" onClick={() => run('dateSettings')}>
          Date & time settings…
        </button>
      </div>
    </>
  )
}

// Preview only. In Windows, the native host can track the edge even while its window is hidden.
function usePreviewHide(
  enabled: boolean,
  opened: boolean,
  height: number,
  revealDelay: number,
  hideDelay: number,
) {
  const [hidden, setHidden] = useState(enabled)
  const cursorY = useRef(Infinity)
  useEffect(() => {
    if (!enabled) {
      setHidden(false)
      return
    }
    if (opened) setHidden(false)
    let pending: number | undefined
    const cancel = () => {
      window.clearTimeout(pending)
      pending = undefined
    }
    const update = (y: number, buttons = 0) => {
      cursorY.current = y
      if (opened) return
      const stay = hidden ? y < 2 && buttons === 0 : y < height
      if (stay === !hidden) {
        cancel()
        return
      }
      if (pending === undefined)
        pending = window.setTimeout(() => setHidden(!stay), hidden ? revealDelay : hideDelay)
    }
    const move = (event: PointerEvent) => update(event.clientY, event.buttons)
    const leave = () => update(Infinity)
    if (!hidden) update(cursorY.current)
    document.addEventListener('pointermove', move)
    document.addEventListener('pointerleave', leave)
    return () => {
      cancel()
      document.removeEventListener('pointermove', move)
      document.removeEventListener('pointerleave', leave)
    }
  }, [enabled, opened, hidden, height, revealDelay, hideDelay])
  return enabled && !opened && hidden
}

function Alpine() {
  const [appearance, setAppearance] = useState(initialAppearance)
  const [panel, setPanel] = useState(host || appearance.visibility === 'autohide' ? '' : 'controls')
  const [anchor, setAnchor] = useState('controls')
  const [back, setBack] = useState('')
  const [message, setMessage] = useState('')
  const [query, setQuery] = useState('')
  const [now, setNow] = useState(new Date())
  const [prefs, setPrefs] = useState<typeof defaults>(stored)
  const [layout, setLayout] = useState(() => initialLayout(stored))
  const barDrag = useBarDrag(layout, setLayout)
  const [overflow, setOverflow] = useState<string[]>([])
  const [until, setUntil] = useState(Number(localStorage.getItem('focus')))
  const pop = useRef<HTMLDivElement>(null)
  const nav = useRef<HTMLElement>(null)
  const [width, setWidth] = useState(window.innerWidth)
  const [stopped, setStopped] = useState(false)
  const remaining = Math.max(0, Math.ceil((until - now.getTime()) / 1000))
  const focus = remaining
    ? Math.floor(remaining / 60) + ':' + String(remaining % 60).padStart(2, '0')
    : ''
  function timer(m: number) {
    const end = m ? Date.now() + m * 60000 : 0
    localStorage.setItem('focus', String(end))
    setUntil(end)
  }
  const open = useCallback((id: string, source = id, previous = '') => {
    setBack(previous)
    setQuery('')
    setAnchor(source)
    setPanel(id)
  }, [])
  const system = useSystem(
    useCallback(
      (e) => {
        if (e.kind === 'material') document.documentElement.dataset.material = e.message
        if (e.kind === 'tint')
          document.documentElement.style.setProperty(
            '--tint',
            'url(data:image/png;base64,' + e.message + ')',
          )
        if (e.kind === 'close') open('')
        if (e.kind === 'search') open('search')
        if (e.kind === 'preferences') open('preferences', 'system')
        if (e.kind === 'error') {
          setMessage(e.message || 'This action is unavailable.')
          open('notice', 'controls')
        }
      },
      [open],
    ),
  )
  const { state: s, change } = system
  const menus = getMenus(s, !!focus)

  useEffect(() => {
    const id = setInterval(() => setNow(new Date()), 1000)
    const resize = () => setWidth(window.innerWidth)
    window.addEventListener('resize', resize)
    return () => {
      clearInterval(id)
      window.removeEventListener('resize', resize)
    }
  }, [])
  useEffect(() => {
    if (until && !remaining) {
      timer(0)
      if (host) send('complete')
      else {
        setMessage('Focus session complete. Time for a break.')
        open('notice')
      }
    }
  }, [remaining, until, open])
  useEffect(() => {
    localStorage.setItem('preferences', JSON.stringify(prefs))
  }, [prefs])
  useEffect(() => {
    localStorage.setItem('layout', JSON.stringify(layout))
  }, [layout])
  useEffect(() => {
    localStorage.setItem('appearance', JSON.stringify(appearance))
  }, [appearance])
  const { height, width: barWidth, visibility, transparent, revealDelay, hideDelay } = appearance
  const moduleIDs = zones
    .flatMap((zone) => layout[zone])
    .filter((id) => (id !== 'focus' || focus) && (id !== 'battery' || s.battery >= 0))
  const menuIDs = ['system', 'application', 'File', 'Edit', 'View', 'Go', 'Window', 'Help', 'more']
  const activeMenus = moduleIDs.filter((id) => menuIDs.includes(id))
  if (overflow.length) activeMenus.push('more')
  const visibleKey = moduleIDs.join('|')
  const barPixels = Math.min(width, Math.max(220, Math.round((width * barWidth) / 100)))
  const inset = Math.floor((width - barPixels) / 2)
  const size = Math.min(1.6, height / 34)
  const [fullScreen, setFullScreen] = useState(!!document.fullscreenElement)
  useEffect(() => {
    const update = () => setFullScreen(!!document.fullscreenElement)
    document.addEventListener('fullscreenchange', update)
    return () => document.removeEventListener('fullscreenchange', update)
  }, [])
  const previewAuto = !host && (visibility === 'autohide' || (visibility === 'maximized' && fullScreen))
  const previewHidden = usePreviewHide(previewAuto, !!panel, height, revealDelay, hideDelay)

  useLayoutEffect(() => {
    send(
      'appearance',
      [
        height,
        inset,
        barPixels,
        visibility,
        Number(transparent),
        revealDelay,
        hideDelay,
        Number(prefs.dark),
      ].join(','),
    )
  }, [height, inset, barPixels, visibility, transparent, revealDelay, hideDelay, prefs.dark])
  useLayoutEffect(() => {
    const container = nav.current
    if (!container) return
    // Measure actual labels, including localized app names, before moving excess items into More.
    const fit = () => {
      const items = [...container.querySelectorAll<HTMLButtonElement>('.bar-button')]
      const more = items.find((item) => item.dataset.id === 'more')
      if (!more) return
      for (const item of items) item.hidden = false
      const buttons = items.filter((item) => item !== more)
      const available =
        container.clientWidth - 2 * parseFloat(getComputedStyle(container).paddingLeft) - 2
      let total = buttons.reduce((n, b) => n + b.getBoundingClientRect().width, 0)
      const priority = [
        'system',
        'controls',
        'calendar',
        'application',
        'search',
        'File',
        'wifi',
        'battery',
        'sound',
        'music',
      ]
      const rank = (b: HTMLButtonElement) => {
        const i = priority.indexOf(b.dataset.id!)
        return i < 0 ? 100 : i
      }
      const hidden = new Set<string>()
      if (total > available) {
        total += more.getBoundingClientRect().width
        for (const item of buttons
          .slice()
          .reverse()
          .sort((a, b) => rank(b) - rank(a))) {
          if (total <= available) break
          total -= item.getBoundingClientRect().width
          hidden.add(item.dataset.id!)
        }
      }
      for (const item of buttons) item.hidden = hidden.has(item.dataset.id!)
      more.hidden = !hidden.size && buttons.length > 0
      const next = buttons.filter((item) => item.hidden).map((item) => item.dataset.id!)
      setOverflow((prev) => (JSON.stringify(prev) === JSON.stringify(next) ? prev : next))
    }
    fit()
    const observer = new ResizeObserver(fit)
    observer.observe(container)
    for (const group of container.querySelectorAll('.bar-group')) observer.observe(group)
    return () => observer.disconnect()
  }, [visibleKey, s.app, barPixels, size, prefs, stopped])

  useLayoutEffect(() => {
    const box = pop.current
    if (!box) {
      send('bounds', '0,0,0,0')
      return
    }
    const place = () => {
      const trigger = [...(nav.current?.querySelectorAll<HTMLButtonElement>('[data-id]') || [])].find(
        (btn) => btn.dataset.id === anchor && !btn.hidden,
      )
      const button = trigger?.getBoundingClientRect()
      const zone = zoneOf(layout, anchor)
      const x =
        panel === 'search' || panel === 'layout' || panel === 'preferences'
          ? (width - box.offsetWidth) / 2
          : !button
            ? (width - box.offsetWidth) / 2
            : zone === 'left'
              ? button.left
              : zone === 'center'
                ? (button.left + button.right - box.offsetWidth) / 2
                : button.right - box.offsetWidth
      box.style.left = Math.round(Math.max(7, Math.min(x, width - box.offsetWidth - 7))) + 'px'
      const rect = box.getBoundingClientRect()
      const radius = parseFloat(getComputedStyle(box).borderTopLeftRadius)
      send('bounds', [rect.left, rect.top, rect.width, rect.height, radius].map(Math.ceil).join(','))
    }
    place()
    const observer = new ResizeObserver(place)
    observer.observe(box)
    return () => observer.disconnect()
  }, [panel, anchor, width, s.app, prefs, layout, appearance, overflow, visibleKey])
  useEffect(() => {
    function keys(e: KeyboardEvent) {
      if (e.ctrlKey && e.altKey && e.code === 'Space') {
        e.preventDefault()
        open('search')
        return
      }
      if (e.key === 'Escape') {
        e.preventDefault()
        open('')
        return
      }
      if (!panel || !pop.current) return
      if (['ArrowLeft', 'ArrowRight'].includes(e.key) && activeMenus.includes(panel)) {
        const index = activeMenus.indexOf(panel)
        const id =
          activeMenus[
            (index + (e.key === 'ArrowRight' ? 1 : -1) + activeMenus.length) % activeMenus.length
          ]
        open(id, overflow.includes(id) ? 'more' : id)
        e.preventDefault()
        return
      }
      if (
        e.target instanceof HTMLSelectElement ||
        panel === 'layout' ||
        (e.target instanceof HTMLInputElement && ['range', 'number'].includes(e.target.type))
      )
        return
      const items = [...pop.current.querySelectorAll<HTMLButtonElement>('.row')]
      if (!items.length) return
      if (panel === 'search' && e.key === 'Enter' && e.target instanceof HTMLInputElement)
        items[0].click()
      if (['ArrowDown', 'ArrowUp'].includes(e.key)) {
        e.preventDefault()
        let index = items.indexOf(document.activeElement as HTMLButtonElement)
        if (index === -1 && e.key === 'ArrowUp') index = 0
        items[(index + (e.key === 'ArrowDown' ? 1 : -1) + items.length) % items.length].focus()
      }
    }
    document.addEventListener('keydown', keys)
    return () => document.removeEventListener('keydown', keys)
  })
  function toggle(k: Option) {
    if (['music', 'sound', 'bluetooth'].includes(k))
      setLayout(move(layout, k, zoneOf(layout, k) === 'hidden' ? 'right' : 'hidden'))
    else setPrefs({ ...prefs, [k]: !prefs[k] })
  }
  function run(action: string) {
    if (action === 'dark') {
      toggle('dark')
      return
    }
    if (action === 'toggleFocus') {
      timer(focus ? 0 : 25)
      return
    }
    if (action === 'search') {
      open('search')
      return
    }
    if (action === 'controls') {
      open('controls')
      return
    }
    if (
      [
        'about',
        'appInfo',
        'preferences',
        'help',
        'wifi',
        'bluetooth',
        'share',
        'cast',
        'focus',
        'layout',
      ].includes(action)
    ) {
      open(action, anchor, panel === 'controls' || panel === 'more' ? panel : '')
      return
    }
    if (!host) {
      if (action === 'quit') {
        setStopped(true)
        open('')
        return
      }
      if (action === 'fullscreen') {
        if (document.fullscreenElement) void document.exitFullscreen()
        else void document.documentElement.requestFullscreen()
        open('')
        return
      }
      const name =
        Object.values(menus)
          .flat()
          .find((r) => r?.[1] === action)?.[0] ||
        (
          { soundSettings: 'Sound settings', dateSettings: 'Date & time settings' } as Record<
            string,
            string
          >
        )[action] ||
        'Windows control'
      setMessage(
        name.replace('…', '') +
          ' is available in Alpine.exe. The browser preview can’t control your Windows desktop.',
      )
      open('notice', anchor, panel)
      return
    }
    const [cmd, id] = action.split(':')
    send(cmd, id)
    open('')
  }
  function activate(id: string) {
    if (id.startsWith('app:')) {
      const app = s.apps.find((a) => a.name === labelFor(id))
      if (app) run('launch:' + app.id)
      else {
        setMessage('This shortcut is no longer available. Choose another app in Customize layout.')
        open('notice', id)
      }
      return
    }
    if (['explorer', 'desktop', 'tasks', 'downloads', 'dark'].includes(id)) {
      run(id)
      open('')
      return
    }
    if (panel === 'more' && id !== 'more') {
      open(id, 'more', 'more')
      return
    }
    open(anchor === id && panel ? '' : id)
  }
  function renderItem(id: string) {
    const icons: Record<string, ReactNode> = {
      system: <span className="windows-logo" />,
      application: <b className="truncate">{s.app}</b>,
      focus: (
        <>
          <Moon size={16} fill="currentColor" />
          <span className="timer">{focus}</span>
        </>
      ),
      music: <CirclePlay size={18} />,
      bluetooth: <Bluetooth size={18} />,
      sound: <SoundIcon system={system} />,
      battery: (
        <>
          {prefs.percent && <span className="percent">{s.battery}%</span>}
          <Battery level={s.battery} charging={s.charging} />
        </>
      ),
      wifi: s.wifi === false ? <WifiOff size={18} /> : <Wifi size={19} strokeWidth={2.6} />,
      search: <Search size={17} strokeWidth={2.5} />,
      controls: <ControlGlyph />,
      calendar: (
        <>
          {prefs.date && (
            <span className="date">
              {now
                .toLocaleDateString('en-US', { weekday: 'short', month: 'short', day: 'numeric' })
                .replace(',', '')}
            </span>
          )}
          <span>
            {now.toLocaleTimeString('en-US', {
              hour: prefs.hour24 ? '2-digit' : 'numeric',
              minute: '2-digit',
              second: prefs.seconds ? '2-digit' : undefined,
              hour12: !prefs.hour24,
            })}
          </span>
        </>
      ),
      preferences: <Settings size={17} />,
      display: <Sun size={18} />,
      dark: <Eclipse size={17} />,
      desktop: <Monitor size={17} />,
      tasks: <PanelsTopLeft size={17} />,
      downloads: <Download size={17} />,
      explorer: <Folder size={18} />,
    }
    const label =
      id === 'application'
        ? s.app
        : id === 'calendar'
          ? 'Calendar'
          : id === 'system'
            ? 'Windows menu'
            : labelFor(id)
    return bar(
      id,
      icons[id] ?? <span className="truncate max-w-36">{label}</span>,
      label,
      id === 'calendar' ? 'clock' : !icons[id] || id === 'application' ? 'text-menu' : '',
    )
  }
  function bar(id: string, content: ReactNode, label = id, extra = '') {
    return (
      <button
        key={id}
        type="button"
        data-id={id}
        draggable={panel === 'layout' && id !== 'more'}
        onDragStart={(e) => {
          if (panel !== 'layout' || id === 'more') {
            e.preventDefault()
            return
          }
          e.dataTransfer.setData('text/plain', id)
          e.dataTransfer.effectAllowed = 'move'
          barDrag.dragging(id)
        }}
        onDragEnd={barDrag.finish}
        aria-label={label}
        aria-expanded={anchor === id && !!panel}
        hidden={id === 'more' ? !overflow.length && moduleIDs.length > 0 : overflow.includes(id)}
        className={'bar-button ' + extra}
        onMouseEnter={() => {
          if (activeMenus.includes(panel) && activeMenus.includes(id)) open(id)
        }}
        onClick={() => activate(id)}
      >
        {content}
      </button>
    )
  }
  function list(rows: Menu) {
    return rows.map((row, i) =>
      row ? (
        <button key={row[1]} className="row" onClick={() => run(row[1])}>
          <span className="truncate">{row[0]}</span>
          {row[2] && <kbd>{row[2]}</kbd>}
        </button>
      ) : (
        <hr key={i} />
      ),
    )
  }
  function heading(text: string) {
    return (
      <div className="heading flex items-center gap-1 mb-2">
        {back && (
          <button className="icon" aria-label="Go back" onClick={() => open(back, anchor)}>
            <ArrowLeft size={17} />
          </button>
        )}
        <h2 className="flex-1">{text}</h2>
        <button aria-label="Close" className="icon" onClick={() => open('')}>
          <X size={16} />
        </button>
      </div>
    )
  }
  const props = { system, run }
  function contents() {
    switch (panel) {
      case 'layout':
        return (
          <LayoutEditor
            barDrag={barDrag}
            layout={layout}
            set={setLayout}
            apps={s.apps}
            done={() => open('preferences', 'system')}
          />
        )
      case 'more':
        return (
          <>
            {overflow.map((id) => (
              <button key={id} className="row" onClick={() => activate(id)}>
                <span className="truncate">{id === 'application' ? s.app : labelFor(id)}</span>
                <ChevronRight size={14} />
              </button>
            ))}
            <hr />
            <button className="row" onClick={() => open('preferences', 'more')}>
              Menu Bar Settings…
            </button>
          </>
        )
      case 'display':
        return <Slider {...props} />
      case 'controls':
        return <Controls {...props} dark={prefs.dark} focus={focus} />
      case 'sound':
        return <Slider {...props} sound />
      case 'music':
        return <Media system={system} />
      case 'calendar':
        return <Calendar run={run} now={now} />
      case 'appInfo':
        return <AppDetails app={s.app} />
      case 'notice':
        return (
          <>
            {heading(host ? 'Alpine' : 'Desktop preview')}
            <p>{message}</p>
          </>
        )
      case 'about':
        return (
          <>
            {heading('Alpine')}
            <p>Windows menu bar · Version 1.3</p>
            <p className="secondary">React, TypeScript & WebView2</p>
            <hr />
            {list([
              ['Using Alpine', 'help'],
              ['Menu Bar Settings…', 'preferences'],
            ])}
          </>
        )
      case 'help':
        return (
          <>
            {heading('Using Alpine')}
            <p>
              Press <b>Ctrl + Alt + Space</b> to search apps and commands. Use the arrow keys to navigate
              menus and Esc to dismiss them.
            </p>
            <p>
              File, Edit and View send standard shortcuts to the last active window. Support varies by
              app.
            </p>
            <p>
              Use the switches icon for Control Center. Focus runs a countdown without changing Windows
              notifications.
            </p>
            {!host && (
              <p className="secondary">
                Browser preview uses sample devices and audio. Run Alpine.exe to connect to Windows.
              </p>
            )}
          </>
        )
      case 'preferences':
        return (
          <>
            {heading('Menu Bar Settings')}
            <AppearanceSettings
              value={appearance}
              set={setAppearance}
              edit={() => open('layout', 'system')}
            />
            <div className="settings-group preference-list">
              {(Object.keys(labels) as Option[]).map((k) => (
                <div className="setting" key={k}>
                  {labels[k]}
                  <Switch
                    label={labels[k]}
                    checked={
                      ['music', 'sound', 'bluetooth'].includes(k)
                        ? zoneOf(layout, k) !== 'hidden'
                        : prefs[k]
                    }
                    toggle={() => toggle(k)}
                  />
                </div>
              ))}
              {host && (
                <div className="setting">
                  Start at sign-in
                  <Switch
                    label="Start at sign-in"
                    checked={s.startup}
                    toggle={() => change('startup')}
                  />
                </div>
              )}
            </div>
            <div className="preference-footer">
              {list([
                ['Using Alpine', 'help'],
                ['Quit Alpine', 'quit'],
              ])}
            </div>
          </>
        )
      case 'focus':
        return (
          <>
            {heading('Focus timer')}
            <p>{focus ? 'Remaining · ' + focus : 'Choose a session length.'}</p>
            {focus ? (
              <button className="row" onClick={() => timer(0)}>
                End Focus
              </button>
            ) : (
              [15, 25, 45, 60].map((m) => (
                <button key={m} className="row" onClick={() => timer(m)}>
                  {m} minutes
                </button>
              ))
            )}
          </>
        )
      case 'battery':
        return (
          <>
            {heading('Battery · ' + s.battery + '%')}
            <p>{s.charging ? 'Connected to power' : 'On battery power'}</p>
            <hr />
            {list(menus.battery)}
          </>
        )
      case 'wifi':
      case 'bluetooth': {
        const label = panel === 'wifi' ? 'Wi-Fi' : 'Bluetooth'
        const active = s[panel]
        return (
          <>
            {heading(label)}
            {active !== null && (
              <div className="setting">
                <span className="truncate">
                  {active ? (panel === 'wifi' && s.network) || 'On' : 'Off'}
                </span>
                <Switch label={label} checked={active} toggle={() => change(panel)} />
              </div>
            )}
            <hr />
            {list(menus[panel])}
          </>
        )
      }
      case 'cast':
      case 'share':
        return (
          <>
            {heading(panel === 'cast' ? 'Screen Mirroring' : 'Nearby Sharing')}
            {list(menus[panel])}
          </>
        )
      case 'search': {
        const apps = s.apps.map(({ name, id }): Row => [name, 'launch:' + id, 'App'])
        const commands = Object.values(menus)
          .flat()
          .filter(
            (r): r is Row => !!r && !['search', 'quit', 'lock', 'close', 'controls'].includes(r[1]),
          )
        const choices = Array.from(new Map([...apps, ...commands].map((r) => [r[1], r])).values())
        const results = query.trim()
          ? choices.filter((r) => r[0].toLowerCase().includes(query.trim().toLowerCase())).slice(0, 10)
          : [...menus.Go.slice(4, 8), ...menus.system.slice(1, 5)]
        return (
          <>
            <div className="flex gap-3 items-center p-2">
              <Search size={21} />
              <input
                autoFocus
                className="min-w-0 flex-1 text-lg outline-none"
                placeholder="Search apps and commands"
                aria-label="Search apps and commands"
                value={query}
                onChange={(e) => setQuery(e.target.value)}
              />
            </div>
            <hr />
            {results.length ? list(results) : <p className="secondary">No matching apps or commands</p>}
          </>
        )
      }
      default:
        return list(menus[panel] ?? [])
    }
  }
  if (stopped)
    return (
      <main className="preview grid place-items-center">
        <button className="tile p-4" onClick={() => setStopped(false)}>
          Restart Alpine
        </button>
      </main>
    )
  return (
    <main
      className={
        (host ? 'native' : 'preview') + (prefs.dark ? ' dark' : '') + (transparent ? ' clear-bar' : '')
      }
      style={
        {
          '--bar-height': height + 'px',
          '--bar-size': size,
          '--bar-width': barPixels + 'px',
          '--bar-inset': inset + 'px',
        } as CSSProperties
      }
      onPointerDown={(e) => {
        if (e.target === e.currentTarget) open('')
      }}
    >
      {!host && (
        <div
          className="dimmer"
          style={{
            background: s.brightness > 76 ? 'white' : 'black',
            opacity: Math.abs(76 - s.brightness) / 105,
          }}
        />
      )}
      <nav
        ref={nav}
        className={previewAuto ? 'auto-bar' : ''}
        inert={previewHidden}
        aria-label="Menu bar"
        onDragOver={panel === 'layout' ? (e) => barDrag.place(e, false) : undefined}
        onDrop={panel === 'layout' ? (e) => barDrag.place(e, true) : undefined}
        onContextMenu={(e) => {
          e.preventDefault()
          open('preferences', 'system')
        }}
        onPointerDown={(e) => {
          if (!(e.target as Element).closest('button')) open('')
        }}
      >
        {zones.map((zone) => (
          <div className={'bar-group ' + zone} key={zone} data-area={zone}>
            {layout[zone].filter((id) => moduleIDs.includes(id)).map(renderItem)}
            {zone === 'right' && bar('more', '•••', 'More')}
          </div>
        ))}
        {panel === 'layout' && barDrag.marker !== undefined && (
          <span className="insert-mark" style={{ left: barDrag.marker }} />
        )}
      </nav>
      {panel && (
        <div
          key={panel}
          ref={pop}
          role="dialog"
          aria-label={panel}
          className={'panel ' + panel + (menuIDs.includes(panel) ? ' menu' : '')}
        >
          {contents()}
        </div>
      )}
    </main>
  )
}
createRoot(document.getElementById('root')!).render(<Alpine />)
