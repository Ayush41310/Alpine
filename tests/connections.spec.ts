import { test, expect } from '@playwright/test'

test('select and connect to saved, secured and open networks, and pair devices', async ({ page }) => {
  await page.goto('/')
  const button = (name: string) => page.getByRole('button', { name, exact: true })
  const wifi = button('Wi-Fi')
  await wifi.hover()
  await expect(wifi).toHaveAttribute('title', /Home Wi-Fi/)
  await expect(button('Bluetooth devices')).toHaveAttribute(
    'title',
    /Studio Headphones, Bluetooth Mouse/,
  )
  await wifi.click()
  await expect(button('Connect')).toHaveCount(0)
  await button('Studio 5G').click()
  await expect(page.getByLabel('Connected network')).toContainText('Home Wi-Fi')
  await expect(page.getByLabel('Network password')).toHaveCount(0)
  await button('Connect').click()
  await expect(wifi).toHaveAttribute('title', /Studio 5G/)
  await button('North Loft').click()
  const password = page.getByLabel('Network password')
  await expect(password).toBeFocused()
  await expect(password).toHaveAttribute('type', 'password')
  await page.screenshot({ path: '.cache/join.png' })
  await password.fill('pass&word')
  await password.press('Enter')
  await expect(page.getByLabel('Connected network')).toContainText('North Loft')
  await button('Guest Wi-Fi').click()
  await expect(password).toHaveCount(0)
  await button('Connect').click()
  await expect(wifi).toHaveAttribute('title', /Guest Wi-Fi/)
  await button('Control Center').click()
  await button('Menu bar settings').click()
  await page.getByRole('switch', { name: 'Bluetooth' }).click()
  await page.keyboard.press('Escape')
  const bt = button('Bluetooth')
  await bt.hover()
  await expect(bt).toHaveAttribute('title', /Bluetooth Mouse/)
  await bt.click()
  for (const name of ['Wireless Keyboard', 'Pixel Buds']) {
    await button(name).click()
    await button('Connect').click()
    await expect(page.getByRole('region', { name: 'Connected' })).toContainText(name)
    await expect(bt).toHaveAttribute('title', new RegExp(name))
  }
  await button('Sound').click()
  await expect(page.getByLabel('Sound output')).toContainText('Headphones (Studio Headphones)')
  await expect(page.getByText('Default output')).toBeVisible()
  await expect(button('Volume mixer…')).toBeVisible()
  await page.screenshot({ path: '.cache/sound.png', animations: 'disabled' })
  await button('Mute').click()
  await expect(page.locator('[data-id=sound]')).toHaveAttribute('title', /Muted/)
})

test('host receives a stable selection and live brightness during a drag', async ({ page }) => {
  await page.addInitScript(() => {
    const bus = new EventTarget()
    const status = (data: object) =>
      bus.dispatchEvent(new MessageEvent('message', { data: { kind: 'status', ...data } }))
    Object.assign(window.chrome, {
      webview: Object.assign(bus, {
        postMessage({ action, value }: { action: string; value: string }) {
          if (action === 'ready')
            status({
              wifi: true,
              brightness: 55,
              volume: 32,
              output: 'Laptop speakers',
              networks: [
                { id: 'known', name: 'Cafe', secure: true, saved: true, signal: 72 },
                { id: 'new', name: 'Cafe', secure: true, saved: false, signal: 68 },
              ],
            })
          if (action === 'join') {
            const { radio, id, password } = JSON.parse(value)
            sessionStorage.request = [radio, id, password.length].join('/')
            status({ joining: id, joinRadio: radio })
          }
          if (action === 'brightness') sessionStorage.drag = (sessionStorage.drag ?? '') + value + ','
        },
      }),
    })
  })
  await page.goto('/')
  await page.locator('[data-id=wifi]').click()
  await page.getByRole('button', { name: 'Cafe' }).last().click()
  const field = page.getByLabel('Network password')
  await field.fill('sample123')
  await page.getByRole('button', { name: 'Connect', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Connecting…' })).toBeDisabled()
  await expect(field).toHaveValue('')
  expect(await page.evaluate(() => sessionStorage.request)).toBe('wifi/new/9')
  expect(await page.evaluate(() => JSON.stringify(localStorage))).not.toContain('sample123')
  await page.evaluate(() =>
    window.chrome.webview.dispatchEvent(
      new MessageEvent('message', {
        data: { kind: 'status', joining: '', joinIssue: 'Check the password.' },
      }),
    ),
  )
  await expect(page.getByRole('alert')).toContainText('Check the password.')
  await page.locator('[data-id=sound]').click()
  await expect(page.getByLabel('Sound output')).toContainText('Laptop speakers')
  await page.locator('[data-id=controls]').click()
  const box = await page.getByRole('slider', { name: 'Display' }).boundingBox()
  if (!box) throw Error('Brightness slider missing')
  await page.mouse.move(box.x + box.width * 0.55, box.y + box.height / 2)
  await page.mouse.down()
  await page.mouse.move(box.x + box.width * 0.85, box.y + box.height / 2, { steps: 8 })
  const updates = await page.evaluate(() => sessionStorage.drag.split(',').filter(Boolean).map(Number))
  expect(updates.length).toBeGreaterThan(3)
  expect(updates.at(-1)).toBeGreaterThan(75)
  await page.mouse.up()
})
