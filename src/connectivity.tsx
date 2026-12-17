import { useEffect, useState, useRef, type ReactNode } from 'react'
import {
  Bluetooth,
  BluetoothConnected,
  Check,
  ChevronRight,
  LockKeyhole,
  Radio,
  RefreshCw,
  Wifi,
  WifiHigh,
  WifiLow,
  WifiOff,
} from 'lucide-react'
import { Switch, type Props } from './controls'
import { send, host, type Network, type Peripheral } from './system'

type Kind = 'wifi' | 'bluetooth'

type ListProps = Props & { selected: string; select: (id: string) => void }

function Choice({
  item,
  children,
  selected,
  select,
  system,
  run,
}: ListProps & {
  item: Network | Peripheral
  children: ReactNode
}) {
  const s = system.state
  const wifi = 'secure' in item
  const windows = wifi && item.windowsOnly
  const password = wifi && item.secure && !item.saved && !windows
  const active = selected === item.id || s.joining === item.id
  const busy = s.joining === item.id
  const details = useRef<HTMLFormElement>(null)
  const secret = useRef<HTMLInputElement>(null)
  useEffect(() => {
    if (!active) return
    details.current?.scrollIntoView({ block: 'nearest' })
    if (!busy) secret.current?.focus({ preventScroll: true })
  }, [active, busy])
  return (
    <div className="choice">
      <button
        className="device-line"
        aria-expanded={active}
        aria-label={item.name}
        disabled={!!s.joining || (!wifi && s.bluetooth === false)}
        onClick={() => {
          system.clearJoinIssue()
          select(active ? '' : item.id)
        }}
      >
        {children}
        <ChevronRight size={14} className="disclosure" />
      </button>
      {active && (
        <form
          className="join"
          ref={details}
          autoComplete="off"
          onSubmit={(e) => {
            e.preventDefault()
            if (s.joining) return
            if (windows) {
              run('networkPicker')
              return
            }
            system.join(wifi ? 'wifi' : 'bluetooth', item.id, secret.current?.value ?? '')
            if (secret.current) secret.current.value = ''
          }}
        >
          {password && (
            <input
              ref={secret}
              type="password"
              placeholder="Network password"
              required
              minLength={8}
              maxLength={64}
              autoComplete="new-password"
              aria-label="Network password"
              disabled={busy}
            />
          )}
          <span className="secondary text-xs flex-1">
            {windows
              ? 'Finish setup in Windows'
              : wifi
                ? item.saved
                  ? 'Saved network'
                  : item.secure
                    ? ''
                    : 'Open network'
                : item.paired
                  ? 'Paired device'
                  : 'Confirm pairing in Windows'}
          </span>
          <button type="submit" disabled={!!s.joining}>
            {busy ? 'Connecting…' : 'Connect'}
          </button>
        </form>
      )}
    </div>
  )
}

function WifiList(props: ListProps) {
  const {
    system: { state: s },
    run,
  } = props
  const connected = s.networks.filter((n) => n.connected)
  const name = connected.length ? connected.map((n) => n.name).join(', ') : s.network
  const networks = s.networks.filter((n) => !n.connected && (connected.length > 0 || n.name !== name))
  return (
    <>
      {name && (
        <section aria-label="Connected network" className="tile radio-list">
          <div className="device-line">
            <div className="bubble connected">
              <Wifi size={18} />
            </div>
            <div className="min-w-0 flex-1">
              <strong className="device-name">{name}</strong>
              <span className="secondary text-xs">
                Connected{connected.length === 1 ? ' · ' + connected[0].signal + '% signal' : ''}
              </span>
            </div>
            <Check size={18} className="radio-check" />
          </div>
        </section>
      )}
      <section aria-label="Available networks" className="tile radio-list">
        {networks.map((n) => {
          const Icon = n.signal > 70 ? Wifi : n.signal > 40 ? WifiHigh : WifiLow
          return (
            <Choice key={n.id} item={n} {...props}>
              <Icon size={18} />
              <span className="device-name flex-1">{n.name}</span>
              {n.saved && <span className="secondary text-xs">Saved</span>}
              {n.secure ? (
                <LockKeyhole size={13} aria-label="Secured" />
              ) : (
                <span className="secondary text-xs">Open</span>
              )}
              <span className="quality secondary" title="Signal strength">
                {n.signal}%
              </span>
            </Choice>
          )
        })}
        {!!s.wifiIssue && (
          <div className="discovery-note">
            {s.wifiIssue === 'permission' ? (
              <>
                Windows blocked the Wi-Fi list. Check location access for desktop apps.
                <button className="link" onClick={() => run('locationSettings')}>
                  Location settings…
                </button>
              </>
            ) : s.wifiIssue === 'adapter' ? (
              'No Wi-Fi adapter detected.'
            ) : (
              'Windows could not list nearby networks.'
            )}
          </div>
        )}
        {!networks.length && !s.wifiIssue && (
          <div className="discovery-note">
            {s.wifiScanning ? 'Looking for networks…' : 'No other networks found.'}
          </div>
        )}
        <button className="row" onClick={() => run('networkPicker')}>
          Connect to a network…
          <ChevronRight size={15} />
        </button>
      </section>
    </>
  )
}

function BluetoothList(props: ListProps) {
  const s = props.system.state
  const devices =
    s.bluetooth === false
      ? s.peripherals.filter((d) => d.paired).map((d) => ({ ...d, connected: false }))
      : s.peripherals
  const groups = [
    { title: 'Connected', items: devices.filter((d) => d.connected) },
    { title: 'Paired', items: devices.filter((d) => !d.connected && d.paired) },
    { title: 'Nearby', items: devices.filter((d) => !d.connected && !d.paired) },
  ]
  return (
    <>
      {groups.map(
        ({ title, items }) =>
          items.length > 0 && (
            <section key={title} className="tile radio-list" aria-label={title}>
              <h3>{title}</h3>
              {items.map((d) =>
                d.connected ? (
                  <div className="device-line" key={d.id}>
                    <BluetoothConnected className="radio-check" size={18} />
                    <span className="device-name flex-1">{d.name}</span>
                    <Check size={17} aria-label="Connected" className="radio-check" />
                  </div>
                ) : (
                  <Choice key={d.id} item={d} {...props}>
                    <Bluetooth size={18} />
                    <span className="device-name flex-1">{d.name}</span>
                  </Choice>
                ),
              )}
            </section>
          ),
      )}
      {s.bluetooth === false ? (
        <div className="discovery-note">Turn on Bluetooth to find nearby devices.</div>
      ) : s.btIssue ? (
        <div className="discovery-note">
          Windows couldn’t finish discovery. Check Bluetooth settings.
        </div>
      ) : (
        groups[2].items.length === 0 && (
          <div className="discovery-note">
            {s.btScanning
              ? 'Looking for devices…'
              : 'No other devices found. Put a device in pairing mode to make it discoverable.'}
          </div>
        )
      )}
    </>
  )
}

export function Connectivity({ radio, system, run }: Props & { radio: Kind }) {
  const s = system.state
  const wifi = radio === 'wifi'
  const title = wifi ? 'Wi-Fi' : 'Bluetooth'
  const on = s[radio]
  const busy = wifi ? s.wifiScanning : s.btScanning
  const Icon = wifi ? (on === false ? WifiOff : Wifi) : Bluetooth
  const [selected, select] = useState('')
  const props = { system, run, selected, select }
  useEffect(() => {
    if (on === false || [...s.networks, ...s.peripherals].some((n) => n.id === selected && n.connected))
      select('')
  }, [on, selected, s.networks, s.peripherals])
  const [previewScan, setPreviewScan] = useState(false)

  useEffect(() => {
    send('discover', radio)
    return () => send('discover', '')
  }, [radio])
  useEffect(() => {
    if (!previewScan) return
    const timer = setTimeout(() => setPreviewScan(false), 700)
    return () => clearTimeout(timer)
  }, [previewScan])
  return (
    <>
      <div className="tile radio-list">
        <div className="device-line">
          <div className={'bubble ' + (on ? 'connected' : 'offline')}>
            <Icon size={19} />
          </div>
          <div className="flex-1">{on === null ? 'Manage in Windows' : on ? 'On' : 'Off'}</div>
          {on !== null && <Switch label={title} checked={on} toggle={() => system.change(radio)} />}
        </div>
        {wifi && (
          <div className="device-line">
            <div className={'bubble ' + (s.hotspot ? 'connected' : 'offline')}>
              <Radio size={19} />
            </div>
            <button className="flex-1 text-left" onClick={() => run('hotspotSettings')}>
              <strong className="flex items-center gap-1">
                Mobile hotspot <ChevronRight size={13} />
              </strong>
              <span className="secondary text-xs">
                {s.hotspotBusy
                  ? 'Updating…'
                  : s.hotspot === null
                    ? 'Open Windows settings'
                    : s.hotspot
                      ? 'On · ' + s.clients + ' connected'
                      : 'Off'}
              </span>
            </button>
            {s.hotspot !== null && (
              <Switch
                label="Mobile hotspot"
                checked={s.hotspot}
                toggle={() => system.change('hotspot')}
              />
            )}
          </div>
        )}
      </div>
      {(!wifi || on !== false) && (
        <>
          <div className="discovery-heading">
            <h3>{wifi ? 'Wi-Fi networks' : 'Bluetooth devices'}</h3>
            <button
              className="icon"
              aria-label={'Refresh ' + (wifi ? 'networks' : 'devices')}
              title="Refresh"
              disabled={!!s.joining}
              onClick={() => {
                system.clearJoinIssue()
                if (host) send('discover', radio)
                else setPreviewScan(true)
              }}
            >
              <RefreshCw className={busy || previewScan ? 'animate-spin' : ''} size={15} />
            </button>
          </div>
          {s.joinRadio === radio && s.joinIssue && (
            <div role="alert" className="discovery-note join-error">
              {s.joinIssue}
            </div>
          )}
          <div className="discovery-items" aria-live="polite">
            {wifi ? <WifiList {...props} /> : <BluetoothList {...props} />}
          </div>
        </>
      )}
      <div className="radio-links">
        <button className="row" onClick={() => run(radio + 'Settings')}>
          {wifi ? 'Wi-Fi settings…' : 'Pair or manage devices…'}
          <ChevronRight size={15} />
        </button>
        {wifi && (
          <button className="row" onClick={() => run('network')}>
            Network & Internet…
            <ChevronRight size={15} />
          </button>
        )}
      </div>
    </>
  )
}
