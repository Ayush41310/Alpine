import { test, expect } from '@playwright/test'

test('upgrade icons and launch a pinned shortcut by current id after reindexing', async ({ page }) => {
  await page.addInitScript(() => {
    if (!localStorage.preferences)
      localStorage.preferences = JSON.stringify({ music: false, bluetooth: true, dark: true })
    const bus = new EventTarget()
    const id = Number(localStorage.id || 7)
    Object.assign(window.chrome, {
      webview: Object.assign(bus, {
        postMessage({ action, value }: { action: string; value: string }) {
          if (action === 'ready')
            bus.dispatchEvent(
              new MessageEvent('message', {
                data: { kind: 'status', apps: [{ name: 'Test shortcut', id }] },
              }),
            )
          if (action === 'launch') localStorage.launched = value
        },
      }),
    })
  })
  await page.goto('/')
  await expect(page.locator('nav [data-id=music]')).toHaveCount(0)
  await expect(page.locator('nav [data-id=bluetooth]')).toBeVisible()
  await expect(page.locator('main')).toHaveClass(/dark/)
  await page.getByRole('button', { name: 'Windows menu' }).click()
  await page.getByText('Menu Bar Settings…', { exact: true }).click()
  await page.getByText('Customize layout').click()
  await page.getByLabel('Pin app').selectOption('app:Test shortcut')
  await expect(page.locator('[data-area=center] [data-id="app:Test shortcut"]')).toBeVisible()
  await page.evaluate(() => (localStorage.id = '23'))
  await page.reload()
  await page.getByRole('button', { name: 'Test shortcut' }).click()
  await expect.poll(() => page.evaluate(() => localStorage.launched)).toBe('23')
})
