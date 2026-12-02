import { expect, test } from '@playwright/test'
import { accounts, disableStaff, newSalesConsultant, PASSWORD } from './support/backend'
import { failOnCspViolations, signIn } from './support/pages'

// The card "Hoạt động" of SCR-STF-03 (docs/screens/SCR-STF-03.md, STF-13) against the API, the Firebase Auth Emulator
// and the web: the Admin opens a new account it created and locked, reads its events, filters them and clears the
// filters. Each flow makes its own account, so no reset.

failOnCspViolations()

test('the Admin reads, filters and clears the activity of an account', async ({ page }) => {
  const staff = await newSalesConsultant(`E2e-activity-${Date.now()}`)
  await disableStaff(staff.id)
  await page.goto('/admin/sign-in')
  await signIn(page, accounts.admin, PASSWORD)
  await expect(page).toHaveURL('/admin/staff')
  await page.goto(`/admin/staff/${staff.id}`)

  const card = page.getByRole('region', { name: 'Hoạt động' })
  const table = card.getByRole('table', { name: 'Hoạt động của tài khoản' })
  await expect(
    page
      .getByRole('navigation', { name: 'Trên trang này' })
      .getByRole('link', { name: 'Hoạt động' }),
  ).toHaveAttribute('href', '#activity')
  // Newest first: the lock, then the creation, both by the Admin on this account.
  await expect(table.getByRole('row').nth(1)).toContainText('Khóa tài khoản')
  await expect(table.getByRole('row').nth(1)).toContainText('Tài khoản này')
  await expect(table.getByRole('row').nth(2)).toContainText('Tạo tài khoản nhân viên')
  await expect(card.getByText('Đã hiện hết hoạt động trong khoảng đã chọn.')).toBeVisible()
  await page.screenshot({
    path: test.info().outputPath('staff-account-activity.png'),
    fullPage: true,
  })

  // The new account did nothing itself.
  await card.getByRole('radio', { name: 'Do nhân viên làm' }).click()
  await expect(page).toHaveURL(/[?&]scope=by/)
  await expect(card.getByText('Không có hoạt động nào trong khoảng đã chọn.')).toBeVisible()

  await card.getByRole('radio', { name: 'Trên tài khoản' }).click()
  await card.getByRole('combobox', { name: 'Loại hoạt động' }).click()
  await page.getByRole('option', { name: 'Khóa tài khoản' }).click()
  await expect(page).toHaveURL(/action=staff\.disabled/)
  await expect(table.getByRole('row')).toHaveCount(2)

  await card.getByRole('button', { name: 'Xóa bộ lọc' }).click()
  await expect(page).toHaveURL(`/admin/staff/${staff.id}`)
  await expect(table.getByRole('row')).toHaveCount(3)
})
