import { expect, test } from '@playwright/test'

test('auto-hide reveals from the edge and keeps open panels accessible', async ({ page }) => {
  await page.goto('/')
  const nav = page.locator('nav')
  const visibility = page.getByLabel('Visibility')
  await page.getByLabel('Menu bar settings', { exact: true }).click()
  await expect(visibility.locator('option')).toHaveText([
    'Docked',
    'Auto-hide',
    'Auto-hide when maximized',
    'Desktop only',
  ])
  await visibility.selectOption('autohide')
  await page.mouse.move(700, 500)
  await page.keyboard.press('Escape')
  await expect(nav).not.toBeInViewport()
  await page.mouse.move(700, 10)
  await page.waitForTimeout(200)
  await expect(nav).not.toBeInViewport()
  await page.mouse.move(700, 0)
  await expect(nav).toBeInViewport({ ratio: 1 })
  await page.mouse.move(710, 20)
  await page.waitForTimeout(500)
  await expect(nav).toBeInViewport({ ratio: 1 })
  await page.getByRole('button', { name: 'File', exact: true }).click()
  await page.mouse.move(850, 450)
  await page.waitForTimeout(500)
  await expect(page.getByText('New Folder')).toBeVisible()
  await expect(nav).toBeInViewport({ ratio: 1 })
  await page.keyboard.press('Escape')
  await expect(nav).not.toBeInViewport()
  await page.reload()
  await expect(nav).toHaveAttribute('inert', '')
  await page.keyboard.press('Control+Alt+Space')
  await expect(page.getByRole('textbox')).toBeVisible()
  await expect(nav).toBeInViewport({ ratio: 1 })
  await page.keyboard.press('Escape')
  await expect(nav).not.toBeInViewport()
  await page.mouse.move(50, 0)
  await expect(nav).toBeInViewport({ ratio: 1 })
  await nav.click({ button: 'right', position: { x: 55, y: 12 } })
  await expect(visibility).toHaveValue('autohide')
  await visibility.selectOption('docked')
  await page.keyboard.press('Escape')
  await page.mouse.move(150, 500)
  await page.waitForTimeout(500)
  await expect(nav).toBeInViewport({ ratio: 1 })
})

test('previous overlay selection migrates to Docked with size and transparency intact', async ({
  page,
}) => {
  await page.addInitScript(() => {
    localStorage.appearance = JSON.stringify({
      visibility: 'overlay',
      width: 75,
      height: 46,
      transparent: true,
    })
  })
  await page.goto('/')
  await page.getByLabel('Menu bar settings', { exact: true }).click()
  await expect(page.getByLabel('Visibility')).toHaveValue('docked')
  expect(await page.evaluate(() => JSON.parse(localStorage.appearance))).toEqual({
    visibility: 'docked',
    revealDelay: 80,
    hideDelay: 260,
    width: 75,
    height: 46,
    transparent: true,
  })
})
