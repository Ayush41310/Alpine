import { useState, type CSSProperties, type DragEvent } from 'react'
import {
  ChevronLeft,
  ChevronRight,
  GripVertical,
  Plus,
  RotateCcw,
  SlidersHorizontal,
} from 'lucide-react'
import { Switch } from './controls'
import type { Item } from './system'

export const zones = ['left', 'center', 'right'] as const
type Zone = (typeof zones)[number]
type Location = Zone | 'hidden'
export type Layout = Record<Zone, string[]>
export const names: Record<string, string> = {
  system: 'Windows',
  application: 'Active app',
  File: 'File',
  Edit: 'Edit',
  View: 'View',
  Go: 'Go',
  Window: 'Window',
  Help: 'Help',
  focus: 'Focus',
  music: 'Now Playing',
  bluetooth: 'Bluetooth',
  sound: 'Sound',
  battery: 'Battery',
  wifi: 'Wi-Fi',
  search: 'Search',
  controls: 'Control Center',
  calendar: 'Clock',
  display: 'Brightness',
  preferences: 'Settings',
  explorer: 'Explorer',
  dark: 'Dark Mode',
  desktop: 'Show desktop',
  tasks: 'Task View',
  downloads: 'Downloads',
}
export const defaults: Layout = {
  left: ['system', 'application', 'File', 'Edit', 'View', 'Go', 'Window', 'Help'],
  center: [],
  right: ['focus', 'music', 'sound', 'battery', 'wifi', 'search', 'controls', 'calendar'],
}
export const labelFor = (id: string) => (id.startsWith('app:') ? id.slice(4) : names[id] || id)
export const zoneOf = (layout: Layout, id: string): Location =>
  zones.find((z) => layout[z].includes(id)) || 'hidden'

export function move(layout: Layout, id: string, zone: Location, index?: number) {
  const next: Layout = { left: [], center: [], right: [] }
  for (const key of zones) next[key] = layout[key].filter((item) => item !== id)
  if (zone !== 'hidden') next[zone].splice(index ?? next[zone].length, 0, id)
  return next
}

export function initialLayout(old: Record<string, boolean>): Layout {
  const saved = JSON.parse(localStorage.getItem('layout') || 'null')
  if (saved && zones.every((z) => Array.isArray(saved[z]))) {
    const result: Layout = { left: [], center: [], right: [] }
    for (const z of zones)
      for (const id of saved[z]) {
        if (
          typeof id === 'string' &&
          (Object.hasOwn(names, id) || id.startsWith('app:')) &&
          zoneOf(result, id) === 'hidden'
        )
          result[z].push(id)
      }
    return result
  }
  let layout = defaults
  if (old.bluetooth) layout = move(layout, 'bluetooth', 'right', 2)
  for (const key of ['music', 'sound']) if (!old[key]) layout = move(layout, key, 'hidden')
  return layout
}

export const appearance = {
  height: 34,
  width: 100,
  transparent: false,
  visibility: 'docked',
  revealDelay: 80,
  hideDelay: 260,
}
export type Appearance = typeof appearance
const clampDelay = (v: number, defaultMs: number) =>
  Number.isFinite(v) ? Math.max(0, Math.min(5000, Math.round(v))) : defaultMs
export function initialAppearance(): Appearance {
  const value = { ...appearance, ...JSON.parse(localStorage.getItem('appearance') || '{}') }
  return {
    height: Math.max(22, Math.min(120, Math.round(value.height) || 34)),
    width: Math.max(15, Math.min(100, Math.round(value.width) || 100)),
    transparent: !!value.transparent,
    revealDelay: clampDelay(value.revealDelay, appearance.revealDelay),
    hideDelay: clampDelay(value.hideDelay, appearance.hideDelay),
    visibility: ['docked', 'autohide', 'maximized', 'desktop'].includes(value.visibility)
      ? value.visibility
      : 'docked',
  }
}

function track(value: number, min: number, max: number): CSSProperties {
  return { '--progress': ((value - min) / (max - min)) * 100 + '%' } as CSSProperties
}

function DelayField({ title, ms, update }: { title: string; ms: number; update: (ms: number) => void }) {
  const [draft, setDraft] = useState<string | null>(null)
  return (
    <div className="delay-field">
      <span>{title}</span>
      <input
        type="range"
        min={0}
        max={5000}
        step={1}
        style={track(ms, 0, 5000)}
        aria-label={title}
        value={ms}
        aria-valuetext={ms + ' milliseconds'}
        onChange={(e) => update(e.target.valueAsNumber)}
      />
      <label>
        <input
          type="number"
          min={0}
          max={5000}
          aria-label={title + ' in milliseconds'}
          value={draft ?? ms}
          onChange={(e) => {
            setDraft(e.target.value)
            if (e.target.value !== '') update(clampDelay(e.target.valueAsNumber, ms))
          }}
          onBlur={() => setDraft(null)}
          onKeyDown={(e) => {
            if (e.key === 'Enter') e.currentTarget.blur()
          }}
        />
        ms
      </label>
    </div>
  )
}

export function AppearanceSettings({
  value,
  set,
  edit,
}: {
  value: Appearance
  set: (next: Appearance) => void
  edit: () => void
}) {
  const descriptions: Record<string, string> = {
    docked: 'Maximized windows leave room for the bar.',
    autohide: 'Move the pointer to the top edge to reveal the bar, even over maximized windows.',
    maximized: 'Visible on the desktop. Move to the top edge to reveal it over a maximized window.',
    desktop: 'The bar hides when a window is maximized on this display.',
  }
  return (
    <div className="appearance-settings">
      <button className="arrange" onClick={edit}>
        <SlidersHorizontal size={16} />
        Customize layout
        <ChevronRight className="ml-auto" size={16} />
      </button>
      <div className="settings-group">
        <div className="setting">
          Visibility
          <select
            aria-label="Visibility"
            value={value.visibility}
            onChange={(e) => set({ ...value, visibility: e.target.value })}
          >
            <option value="docked">Docked</option>
            <option value="autohide">Auto-hide</option>
            <option value="maximized">Auto-hide when maximized</option>
            <option value="desktop">Desktop only</option>
          </select>
        </div>
        <p className="secondary hint">{descriptions[value.visibility]}</p>
        {['autohide', 'maximized'].includes(value.visibility) && (
          <div className="timing">
            <DelayField
              title="Reveal delay"
              ms={value.revealDelay}
              update={(revealDelay) => set({ ...value, revealDelay })}
            />
            <DelayField
              title="Hide delay"
              ms={value.hideDelay}
              update={(hideDelay) => set({ ...value, hideDelay })}
            />
            <button
              className="link"
              onClick={() =>
                set({ ...value, revealDelay: appearance.revealDelay, hideDelay: appearance.hideDelay })
              }
            >
              Reset delays
            </button>
          </div>
        )}
      </div>
      <div className="settings-group">
        <div className="setting">
          Transparent menu bar
          <Switch
            label="Transparent menu bar"
            checked={value.transparent}
            toggle={() => set({ ...value, transparent: !value.transparent })}
          />
        </div>
        {(['height', 'width'] as const).map((k) => {
          const title = k === 'height' ? 'Height' : 'Width'
          const min = k === 'height' ? 22 : 15
          const max = k === 'height' ? 120 : 100
          return (
            <label className="dimension" key={k}>
              {title}
              <input
                type="range"
                aria-label={'Bar ' + k}
                min={min}
                max={max}
                style={track(value[k], min, max)}
                value={value[k]}
                onChange={(e) => set({ ...value, [k]: e.target.valueAsNumber })}
              />
              <output>
                {value[k]}
                {k === 'height' ? ' px' : '%'}
              </output>
            </label>
          )
        })}
        <button className="link" onClick={() => set({ ...value, height: 34, width: 100 })}>
          Reset size
        </button>
      </div>
    </div>
  )
}

export function useBarDrag(layout: Layout, set: (next: Layout) => void) {
  const [drag, dragging] = useState('')
  const [marker, mark] = useState<number>()
  const finish = () => {
    dragging('')
    mark(undefined)
  }
  function place(e: DragEvent<HTMLElement>, commit: boolean) {
    if (!drag) return
    e.preventDefault()
    const nav = e.currentTarget
    const rect = nav.getBoundingClientRect()
    const target = (e.target as HTMLElement).closest<HTMLElement>('[data-area]')
    const fraction = (e.clientX - rect.left) / rect.width
    const zone =
      zones.find((z) => z === target?.dataset.area) ??
      (fraction < 1 / 3 ? 'left' : fraction > 2 / 3 ? 'right' : 'center')
    const group = nav.querySelector<HTMLElement>('[data-area="' + zone + '"]')!
    const buttons = [...group.querySelectorAll<HTMLButtonElement>('button:not([hidden])')].filter(
      (b) => b.dataset.id !== drag && b.dataset.id !== 'more',
    )
    const before = buttons.find((b) => {
      const box = b.getBoundingClientRect()
      return e.clientX < box.left + box.width / 2
    })
    const x =
      before?.getBoundingClientRect().left ??
      buttons.at(-1)?.getBoundingClientRect().right ??
      group.getBoundingClientRect().left
    mark(x - rect.left)
    if (commit) {
      const position = before
        ? layout[zone].filter((id) => id !== drag).indexOf(before.dataset.id!)
        : undefined
      set(move(layout, drag, zone, position))
      finish()
    }
  }
  return { drag, dragging, marker, finish, place }
}

export function LayoutEditor({
  layout,
  set,
  apps,
  done,
  barDrag,
}: {
  layout: Layout
  set: (next: Layout) => void
  apps: Item[]
  done: () => void
  barDrag: ReturnType<typeof useBarDrag>
}) {
  const [selected, select] = useState('')
  const { drag, dragging, finish } = barDrag
  const [over, hover] = useState('')
  const location = zoneOf(layout, selected)
  const index = location === 'hidden' ? -1 : layout[location].indexOf(selected)
  const hidden = Object.keys(names).filter((id) => zoneOf(layout, id) === 'hidden')
  const drop = (e: DragEvent, zone: Location, before?: string) => {
    e.preventDefault()
    e.stopPropagation()
    if (!drag) return
    if (drag !== before) {
      const position =
        zone !== 'hidden' && before ? layout[zone].filter((x) => x !== drag).indexOf(before) : undefined
      set(move(layout, drag, zone, position))
    }
    select(drag)
    finish()
    hover('')
  }
  return (
    <>
      <div className="flex justify-between items-center">
        <h2>Customize layout</h2>
        <button className="done" onClick={done}>
          Done
        </button>
      </div>
      <p className="hint secondary">
        Drag items onto the bar or between sections. You can also select an item and use the controls
        below.
      </p>
      {([...zones, 'hidden'] as const).map((zone) => (
        <section
          key={zone}
          className={'drop-zone ' + (over === zone ? 'receiving' : '')}
          data-zone={zone}
          onDragOver={(e) => {
            e.preventDefault()
            hover(zone)
          }}
          onDrop={(e) => drop(e, zone)}
        >
          <h3>{zone === 'hidden' ? 'Hidden' : zone}</h3>
          <div className="chips">
            {(zone === 'hidden' ? hidden : layout[zone]).map((id) => (
              <button
                key={id}
                className={'chip ' + (over === id ? 'before-chip' : '')}
                draggable
                data-item={id}
                aria-pressed={selected === id}
                onClick={() => select(id)}
                onDragStart={(e) => {
                  e.dataTransfer.setData('text/plain', id)
                  e.dataTransfer.effectAllowed = 'move'
                  dragging(id)
                  select(id)
                }}
                onDragEnd={() => {
                  finish()
                  hover('')
                }}
                onDragOver={(e) => {
                  e.preventDefault()
                  e.stopPropagation()
                  hover(id)
                }}
                onDrop={(e) => drop(e, zone, id)}
              >
                <GripVertical size={12} />
                <span className="truncate">{labelFor(id)}</span>
              </button>
            ))}
            {zone !== 'hidden' && !layout[zone].length && (
              <span className="empty-zone secondary">Drop here</span>
            )}
          </div>
        </section>
      ))}
      {selected === 'focus' && <p className="secondary hint">Focus appears while a timer is running.</p>}
      {selected === 'battery' && (
        <p className="secondary hint">Battery appears on devices with a battery.</p>
      )}
      <div className="move-tools">
        <span className="truncate flex-1">{selected ? labelFor(selected) : 'Select an item'}</span>
        <button
          className="icon"
          aria-label="Move earlier"
          disabled={index <= 0}
          onClick={() => set(move(layout, selected, location, index - 1))}
        >
          <ChevronLeft size={16} />
        </button>
        <button
          className="icon"
          aria-label="Move later"
          disabled={location === 'hidden' || index === layout[location].length - 1}
          onClick={() => set(move(layout, selected, location, index + 1))}
        >
          <ChevronRight size={16} />
        </button>
        <select
          disabled={!selected}
          aria-label="Place item"
          value={location}
          onChange={(e) => set(move(layout, selected, e.target.value as Location))}
        >
          <option value="left">Left</option>
          <option value="center">Center</option>
          <option value="right">Right</option>
          <option value="hidden">{selected.startsWith('app:') ? 'Unpin' : 'Hidden'}</option>
        </select>
      </div>
      <div className="layout-footer">
        {apps.length > 0 && (
          <label className="add-app">
            <Plus size={15} />
            Pin app
            <select
              aria-label="Pin app"
              value=""
              onChange={(e) => {
                const id = e.target.value
                if (id) {
                  set(move(layout, id, 'center'))
                  select(id)
                }
              }}
            >
              <option value="">Select an app</option>
              {apps
                .map(({ name }) => 'app:' + name)
                .filter((id) => zoneOf(layout, id) === 'hidden')
                .map((id) => (
                  <option key={id} value={id}>
                    {labelFor(id)}
                  </option>
                ))}
            </select>
          </label>
        )}
        <button
          className="link flex items-center gap-1 ml-auto"
          onClick={() => {
            select('')
            set(defaults)
          }}
        >
          <RotateCcw size={13} />
          Reset layout
        </button>
      </div>
    </>
  )
}
