import { expect, test, type Page } from '@playwright/test'
import { accounts, newSalesConsultant, PASSWORD } from './support/backend'
import { failOnCspViolations, signIn } from './support/pages'

// SCR-STF-03 Staff account, the edits of STF-11 (docs/screens/SCR-STF-03.md; R-USR-20, R-USR-24, DEC-132) against the
// API, the Firebase Auth Emulator and the web: the Admin changes the details of a new account in the sheet "Cập nhật
// thông tin", and its roles in the dialog "Sửa vai trò" opened by the address of the row menu of SCR-STF-01. Each flow
// makes its own account, so no reset.

failOnCspViolations()

async function signedInAdmin(page: Page) {
  await page.goto('/admin/sign-in')
  await signIn(page, accounts.admin, PASSWORD)
  await expect(page).toHaveURL('/admin/staff')
}

const card = (page: Page, title: string) =>
  page
    .locator('[data-slot=card]')
    .filter({ has: page.getByRole('heading', { name: title, exact: true }) })

test('the Admin changes the name and the work phone, and the username stays', async ({ page }) => {
  const staff = await newSalesConsultant(`E2e-edit-${Date.now()}`, 'Nguyễn Văn Sửa')
  await signedInAdmin(page)
  await page.goto(`/admin/staff/${staff.id}`)
  const login = card(page, 'Tài khoản')
  const username = login.locator('dt:text-is("Tên đăng nhập") + dd')
  await expect(username).not.toBeEmpty()
  const before = await username.textContent()

  await card(page, 'Hồ sơ nhân viên').getByRole('button', { name: 'Cập nhật thông tin' }).click()
  const sheet = page.getByRole('dialog', { name: 'Cập nhật thông tin nhân viên' })
  await expect(sheet.getByRole('textbox', { name: /Họ tên/ })).toHaveValue('Nguyễn Văn Sửa')
  await expect(sheet.getByText(/Trường có dấu/)).toBeVisible()
  await sheet.getByRole('textbox', { name: /Họ tên/ }).fill('Nguyễn Văn Đã Sửa')
  await sheet.getByRole('textbox', { name: 'SĐT công việc' }).fill('12')
  await sheet.getByRole('button', { name: 'Lưu' }).click()
  await expect(
    sheet.getByText('SĐT công việc gồm 8 đến 15 chữ số, có thể bắt đầu bằng dấu +.'),
  ).toBeVisible()
  await sheet.getByRole('textbox', { name: 'SĐT công việc' }).fill('0901234567')
  await page.screenshot({ path: test.info().outputPath('staff-update-sheet.png') })
  await sheet.getByRole('button', { name: 'Lưu' }).click()

  await expect(page.getByText('Đã cập nhật thông tin.')).toBeVisible()
  await expect(sheet).toBeHidden()
  await expect(page.getByRole('heading', { level: 1, name: 'Nguyễn Văn Đã Sửa' })).toBeVisible()
  await expect(
    card(page, 'Hồ sơ nhân viên').locator('dt:text-is("SĐT công việc") + dd'),
  ).toHaveText('0901234567')
  // R-USR-24: the username and the email never follow the name.
  await expect(username).toHaveText(before ?? '')
  // The focus goes back to the button that opened the sheet.
  await expect(page.getByRole('button', { name: 'Cập nhật thông tin' })).toBeFocused()
})

test('the row menu opens "Sửa vai trò", which replaces the roles of the account', async ({
  page,
}) => {
  const staff = await newSalesConsultant(`E2e-roles-${Date.now()}`, 'Nguyễn Văn Vai')
  await signedInAdmin(page)
  await page.goto(`/admin/staff/${staff.id}?edit=roles`)

  const dialog = page.getByRole('dialog', { name: 'Sửa vai trò' })
  await expect(dialog).toBeVisible()
  // The query leaves the address without a new history entry.
  await expect(page).toHaveURL(`/admin/staff/${staff.id}`)
  await expect(dialog.getByRole('checkbox', { name: 'Sales Consultant' })).toBeChecked()

  // R-SEC-01: none ticked is refused before sending.
  await dialog.getByRole('checkbox', { name: 'Sales Consultant' }).click()
  await dialog.getByRole('button', { name: 'Lưu' }).click()
  await expect(dialog.getByText('Vui lòng chọn ít nhất một vai trò.')).toBeVisible()

  await dialog.getByRole('checkbox', { name: 'Cashier' }).click()
  await page.screenshot({ path: test.info().outputPath('staff-roles-dialog.png') })
  await dialog.getByRole('button', { name: 'Lưu' }).click()

  await expect(page.getByText('Đã cập nhật vai trò.')).toBeVisible()
  await expect(dialog).toBeHidden()
  const roles = card(page, 'Tài khoản').locator('dt:text-is("Vai trò") + dd').first()
  await expect(roles).toHaveText('Cashier')
})
