import { test, expect } from '@playwright/test'
test('Wi-Fi lists, mobile hotspot, Bluetooth groups and discovery controls', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('button', { name: 'Wi-Fi', exact: true }).click()
  const wifi = page.getByRole('dialog', { name: 'wifi' })
  await expect(wifi.getByLabel('Connected network')).toContainText('Home Wi-Fi')
  await expect(wifi.getByLabel('Available networks')).toContainText('Studio 5G')
  await expect(wifi.getByLabel('Available networks')).not.toContainText('Home Wi-Fi')
  await expect(wifi.getByText('Open', { exact: true })).toBeVisible()
  await page.waitForTimeout(300)
  await page.screenshot({ path: '.cache/wifi.png' })
  const hotspot = wifi.getByRole('switch', { name: 'Mobile hotspot' })
  await hotspot.click()
  await expect(hotspot).toBeChecked()
  await expect(wifi.getByRole('switch', { name: 'Wi-Fi' })).toBeChecked()
  await hotspot.click()
  await expect(hotspot).not.toBeChecked()
  await wifi.getByRole('switch', { name: 'Wi-Fi' }).click()
  await expect(wifi.getByText('Studio 5G')).not.toBeVisible()
  await expect(hotspot).toBeVisible()
  await page.getByRole('button', { name: 'Control Center' }).click()
  await page.getByRole('button', { name: 'Bluetooth devices', exact: true }).click()
  const bt = page.getByRole('dialog', { name: 'bluetooth' })
  await expect(bt.getByRole('region', { name: 'Connected' })).toContainText('Studio Headphones')
  await expect(bt.getByRole('region', { name: 'Connected' })).toContainText('Bluetooth Mouse')
  await expect(bt.getByRole('region', { name: 'Paired' })).toContainText('Wireless Keyboard')
  await expect(bt.getByRole('region', { name: 'Nearby' })).toContainText('Pixel Buds')
  await bt.getByLabel('Refresh devices').click()
  await page.waitForTimeout(850)
  await page.screenshot({ path: '.cache/bluetooth.png' })
  await bt.getByRole('switch', { name: 'Bluetooth' }).click()
  await expect(bt.getByText('Pixel Buds')).not.toBeVisible()
  await bt.getByRole('button', { name: 'Go back' }).click()
  await page.getByRole('button', { name: 'Menu bar settings' }).click()
  await page.getByRole('switch', { name: 'Bluetooth' }).click()
  await page.keyboard.press('Escape')
  await page.getByRole('button', { name: 'Bluetooth', exact: true }).click()
  await bt.getByRole('switch', { name: 'Bluetooth' }).click()
  await expect(bt.getByText('Pixel Buds')).toBeVisible()
})

test('reduced width has curved corners and no menu bar separator', async ({ page }) => {
  await page.goto('/')
  await page.getByLabel('Menu bar settings').click()
  await page.getByLabel('Bar width').press('PageDown')
  await page.keyboard.press('Escape')
  const nav = page.locator('nav')
  await expect(nav).toHaveCSS('box-shadow', 'none')
  await expect(nav).toHaveCSS('border-bottom-left-radius', '14px')
  await expect(nav).toHaveCSS('border-bottom-right-radius', '14px')
  await expect(nav).toHaveCSS('border-bottom-width', '0px')
})
test('Windows permission errors, refresh, live changes and stopping discovery', async ({ page }) => {
  await page.addInitScript(() => {
    const bus = new EventTarget()
    const status = (data: object) =>
      bus.dispatchEvent(new MessageEvent('message', { data: { kind: 'status', ...data } }))
    let requests = 0
    Object.assign(window.chrome, {
      webview: Object.assign(bus, {
        postMessage({ action, value }: { action: string; value: string }) {
          if (action === 'ready') status({ wifi: true, bluetooth: true, hotspot: false })
          if (action === 'hotspot') status({ hotspot: value === 'on', clients: 1, hotspotBusy: false })
          if (action === 'discover') {
            sessionStorage.watching = value
            if (value === 'wifi') {
              requests++
              if (requests === 1) status({ wifiIssue: 'permission' })
              else
                status({
                  wifiIssue: '',
                  networks: [{ name: 'Cafe', connected: true, signal: 88, secure: true }],
                })
            }
            if (value === 'bluetooth')
              status({ peripherals: [{ name: 'Wireless Mouse', connected: true, paired: true }] })
          }
        },
      }),
    })
  })
  await page.goto('/')
  await page.getByRole('button', { name: 'Wi-Fi', exact: true }).click()
  await expect(page.getByText('Location settings…')).toBeVisible()
  await page.getByLabel('Refresh networks').click()
  await expect(page.getByLabel('Connected network')).toContainText('Cafe')
  await page.getByRole('switch', { name: 'Mobile hotspot' }).click()
  await expect(page.getByText('On · 1 connected')).toBeVisible()
  await page.getByLabel('Control Center', { exact: true }).click()
  await page.getByRole('button', { name: 'Bluetooth devices', exact: true }).click()
  await expect(page.getByRole('region', { name: 'Connected' })).toContainText('Wireless Mouse')
  await page.evaluate(() =>
    window.chrome.webview.dispatchEvent(
      new MessageEvent('message', {
        data: {
          kind: 'status',
          peripherals: [{ name: 'Wireless Mouse', connected: false, paired: true }],
        },
      }),
    ),
  )
  await expect(page.getByRole('region', { name: 'Paired' })).toContainText('Wireless Mouse')
  await expect(page.getByRole('region', { name: 'Connected' })).not.toBeVisible()
  await page.keyboard.press('Escape')
  await expect.poll(() => page.evaluate(() => sessionStorage.watching)).toBe('')
})
