import { useEffect, useState } from 'react'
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
import { send, host, type State } from './system'

type Kind = 'wifi' | 'bluetooth'

function WifiList({ s, run }: { s: State; run: Props['run'] }) {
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
            <div key={n.name + String(n.secure)} className="device-line">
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
            </div>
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

function BluetoothList({ s }: { s: State }) {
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
              {items.map((d, i) => (
                <div className="device-line" key={i}>
                  {d.connected ? (
                    <BluetoothConnected className="radio-check" size={18} />
                  ) : (
                    <Bluetooth size={18} />
                  )}
                  <span className="device-name flex-1">{d.name}</span>
                  {d.connected && <Check size={17} aria-label="Connected" className="radio-check" />}
                </div>
              ))}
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
              onClick={() => (host ? send('discover', radio) : setPreviewScan(true))}
            >
              <RefreshCw className={busy || previewScan ? 'animate-spin' : ''} size={15} />
            </button>
          </div>
          <div className="discovery-items" aria-live="polite">
            {wifi ? <WifiList s={s} run={run} /> : <BluetoothList s={s} />}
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
