import { host, type State } from './system'

export type Row = [label: string, action: string, shortcut?: string]
export type Menu = (Row | null)[]
export function getMenus(s: State, focus: boolean): Record<string, Menu> {
  const explorer = s.app === 'Explorer'
  return {
    system: [
      ['About Alpine', 'about'],
      ['Menu Bar Settings…', 'preferences'],
      null,
      ['Windows Settings…', 'settings', '⊞ I'],
      ['Task Manager', 'taskManager', 'Ctrl Shift Esc'],
      null,
      ['Lock Screen', 'lock', '⊞ L'],
      ['Power Options…', 'power'],
      null,
      ['Quit Alpine', 'quit'],
    ],
    application: [
      ['About ' + s.app, 'appInfo'],
      ['Open File Explorer', 'explorer', '⊞ E'],
      null,
      ['Menu Bar Settings…', 'preferences'],
      [focus ? 'End Focus' : 'Start Focus', 'focus'],
      null,
      ['Show Desktop', 'desktop', '⊞ D'],
      ['Close Window', 'close', 'Alt F4'],
    ],
    File: [
      ['New Window', 'new', 'Ctrl N'],
      explorer ? ['New Folder', 'folder', 'Ctrl Shift N'] : ['Open…', 'open', 'Ctrl O'],
      ...(!explorer
        ? ([
            ['Save', 'save', 'Ctrl S'],
            ['Print…', 'print', 'Ctrl P'],
          ] as Row[])
        : []),
      null,
      ['Open File Explorer', 'explorer', '⊞ E'],
      ['Run…', 'run', '⊞ R'],
      null,
      ['Close Window', 'close', 'Alt F4'],
    ],
    Edit: [
      ['Undo', 'undo', 'Ctrl Z'],
      ['Redo', 'redo', 'Ctrl Y'],
      null,
      ['Cut', 'cut', 'Ctrl X'],
      ['Copy', 'copy', 'Ctrl C'],
      ['Paste', 'paste', 'Ctrl V'],
      ['Clipboard History', 'clipboard', '⊞ V'],
      null,
      ['Select All', 'all', 'Ctrl A'],
      ['Find…', 'find', 'Ctrl F'],
    ],
    View: [
      ['Zoom In', 'zoomIn', 'Ctrl +'],
      ['Zoom Out', 'zoomOut', 'Ctrl −'],
      ['Actual Size', 'zoomReset', 'Ctrl 0'],
      null,
      ['Refresh', 'refresh', 'F5'],
      ['Full Screen', 'fullscreen', 'F11'],
      null,
      ['Display Settings…', 'displaySettings'],
      ['Menu Bar Settings…', 'preferences'],
    ],
    Go: [
      ['Back', 'back', 'Alt ←'],
      ['Forward', 'forward', 'Alt →'],
      ['Up One Level', 'up', 'Alt ↑'],
      null,
      ['Home', 'home'],
      ['Desktop', 'desktopFolder'],
      ['Documents', 'documents'],
      ['Downloads', 'downloads'],
      ['Pictures', 'pictures'],
      ['Music', 'music'],
      ['Videos', 'videos'],
      null,
      ['This PC', 'explorer'],
      ['Recycle Bin', 'recycle'],
    ],
    Window: [
      ['Minimize', 'minimize'],
      ['Maximize', 'maximize'],
      ['Restore', 'restore'],
      null,
      ['Snap Left', 'left', '⊞ ←'],
      ['Snap Right', 'right', '⊞ →'],
      ['Task View', 'tasks', '⊞ Tab'],
      ['Show Desktop', 'desktop', '⊞ D'],
      ...(s.windows.length ? [null, ...s.windows.map((w) => [w.name, 'window:' + w.id] as Row)] : []),
    ],
    Help: [
      ['Search Commands…', 'search', 'Ctrl Alt Space'],
      ['Using Alpine', 'help'],
      ['About Alpine', 'about'],
    ],
    wifi: [
      ['Wi-Fi Settings…', 'wifiSettings'],
      ['Network & Internet…', 'network'],
    ],
    bluetooth: [['Bluetooth Settings…', 'bluetoothSettings']],
    battery: [['Power & Battery Settings…', 'power']],
    share: [['Nearby Sharing Settings…', 'shareSettings']],
    cast: [
      ['Connect to a Wireless Display', 'connect', '⊞ K'],
      ['Projection Options', 'project', '⊞ P'],
    ],
    ...(!host ? { preview: [['Resume Preview', 'controls']] as Menu } : {}),
  }
}
