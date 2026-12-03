import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeAll, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import type { StaffActivity } from '../hooks/use-staff-activity'
import type { ActivityFilters } from '../utils/staff-activity'
import { StaffActivityFields } from './staff-activity-fields'

// The fields of the activity filters (SCR-STF-03, STF-13, DEC-134 (2)): the range picker, the Selects "Loại hoạt động"
// and "Khu vực" with "Tất cả" for no filter, and the ToggleGroup "Liên quan"; each change goes to setFilters at once.

// jsdom has neither, and the Select of Radix uses both when it opens (as in staff-list-screen.test.tsx).
beforeAll(() => {
  window.HTMLElement.prototype.hasPointerCapture ??= () => false
  window.HTMLElement.prototype.scrollIntoView ??= (() =>
    Promise.resolve()) as unknown as HTMLElement['scrollIntoView']
})

const TODAY = '2026-11-30'

function renderFields(changes: Partial<ActivityFilters> = {}, today = TODAY) {
  const setFilters = vi.fn()
  const filters: ActivityFilters = { from: '2026-11-01', to: today, scope: 'all', ...changes }
  renderWithProviders(
    <StaffActivityFields activity={{ filters, today, setFilters } as unknown as StaffActivity} />,
  )
  return { setFilters, user: userEvent.setup() }
}

/**
 * The button of `day` (`yyyy-MM-dd`) in the open calendar, in the grid of its own month: react-day-picker marks each cell
 * with its day, also those of the days of the next or previous month it shows outside a month (`data-outside`).
 */
const dayButton = (day: string) => {
  const button = document.querySelector<HTMLButtonElement>(
    `td[data-day="${day}"]:not([data-outside]) button`,
  )
  if (!button) throw new Error(`no day ${day} in the calendar`)
  return button
}

describe('the activity filter fields', () => {
  it('names each field by its label and shows "Tất cả" for no filter', () => {
    renderFields()

    // The name starts with the label (aria-labelledby, WCAG 2.5.3); the range is the button's text.
    expect(screen.getByRole('button', { name: /^Khoảng thời gian/ })).toHaveTextContent(
      '01/11/2026 – 30/11/2026',
    )
    expect(screen.getByRole('combobox', { name: 'Loại hoạt động' })).toHaveTextContent('Tất cả')
    expect(screen.getByRole('combobox', { name: 'Khu vực' })).toHaveTextContent('Tất cả')
    const scope = screen.getByRole('radiogroup', { name: 'Liên quan' })
    expect(within(scope).getByRole('radio', { name: 'Tất cả' })).toBeChecked()
  })

  it('shows the action and the area of the filters', () => {
    renderFields({ action: 'staff.disabled', area: 'role' })

    expect(screen.getByRole('combobox', { name: 'Loại hoạt động' })).toHaveTextContent(
      'Khóa tài khoản',
    )
    expect(screen.getByRole('combobox', { name: 'Khu vực' })).toHaveTextContent('Vai trò')
  })

  it('lists every action of the catalog and sends the one chosen, or none for "Tất cả"', async () => {
    const { setFilters, user } = renderFields({ action: 'auth.sign_in' })

    await user.click(screen.getByRole('combobox', { name: 'Loại hoạt động' }))
    const options = screen.getAllByRole('option').map((option) => option.textContent)
    expect(options).toEqual([
      'Tất cả',
      'Đăng nhập',
      'Đổi tên hiển thị',
      'Đổi mật khẩu',
      'Tạo tài khoản nhân viên',
      'Duyệt tài khoản',
      'Từ chối tài khoản',
      'Thu hồi yêu cầu tạo tài khoản',
      'Khóa tài khoản',
      'Khôi phục tài khoản',
      'Cập nhật thông tin nhân viên',
      'Đổi vai trò nhân viên',
      'Tạo vai trò',
      'Cập nhật vai trò',
      'Xóa vai trò',
    ])
    await user.click(screen.getByRole('option', { name: 'Khóa tài khoản' }))
    expect(setFilters).toHaveBeenLastCalledWith({ action: 'staff.disabled' })

    await user.click(screen.getByRole('combobox', { name: 'Loại hoạt động' }))
    await user.click(screen.getByRole('option', { name: 'Tất cả' }))
    expect(setFilters).toHaveBeenLastCalledWith({ action: undefined })
  })

  it('lists the four areas and sends the one chosen, or none for "Tất cả"', async () => {
    const { setFilters, user } = renderFields({ area: 'auth' })

    await user.click(screen.getByRole('combobox', { name: 'Khu vực' }))
    expect(screen.getAllByRole('option').map((option) => option.textContent)).toEqual([
      'Tất cả',
      'Đăng nhập',
      'Tài khoản',
      'Nhân viên',
      'Vai trò',
    ])
    await user.click(screen.getByRole('option', { name: 'Nhân viên' }))
    expect(setFilters).toHaveBeenLastCalledWith({ area: 'staff' })

    await user.click(screen.getByRole('combobox', { name: 'Khu vực' }))
    await user.click(screen.getByRole('option', { name: 'Tất cả' }))
    expect(setFilters).toHaveBeenLastCalledWith({ area: undefined })
  })

  it('sends the scope pressed and keeps it when the pressed one is clicked again', async () => {
    const { setFilters, user } = renderFields()
    const scope = screen.getByRole('radiogroup', { name: 'Liên quan' })

    await user.click(within(scope).getByRole('radio', { name: 'Trên tài khoản' }))
    expect(setFilters).toHaveBeenLastCalledWith({ scope: 'on' })
    await user.click(within(scope).getByRole('radio', { name: 'Tất cả' }))
    expect(setFilters).toHaveBeenCalledTimes(1)
  })
})

describe('the range picker', () => {
  const open = async (user: ReturnType<typeof userEvent.setup>) =>
    user.click(screen.getByRole('button', { name: /^Khoảng thời gian/ }))

  it('applies the range of two clicks in order, whichever comes first, and closes', async () => {
    const { setFilters, user } = renderFields()

    await open(user)
    await user.click(dayButton('2026-11-20'))
    expect(setFilters).not.toHaveBeenCalled()
    await user.click(dayButton('2026-11-10'))

    expect(setFilters).toHaveBeenCalledWith({ from: '2026-11-10', to: '2026-11-20' })
    expect(screen.queryByRole('grid')).not.toBeInTheDocument()

    await open(user)
    await user.click(dayButton('2026-11-03'))
    await user.click(dayButton('2026-11-05'))
    expect(setFilters).toHaveBeenLastCalledWith({ from: '2026-11-03', to: '2026-11-05' })
  })

  it('takes one day when the same day is clicked twice', async () => {
    const { setFilters, user } = renderFields()

    await open(user)
    await user.click(dayButton('2026-11-12'))
    await user.click(dayButton('2026-11-12'))

    expect(setFilters).toHaveBeenCalledWith({ from: '2026-11-12', to: '2026-11-12' })
  })

  it('disables the days after today, and offers no month after it', async () => {
    const { user } = renderFields({}, '2026-11-20')

    await open(user)

    expect(screen.getByRole('button', { name: 'Tháng sau' })).toHaveAttribute(
      'aria-disabled',
      'true',
    )
    expect(dayButton('2026-11-20')).toBeEnabled()
    expect(dayButton('2026-11-21')).toBeDisabled()
  })

  it('disables the days more than 92 days after the first click', async () => {
    const { user } = renderFields({ from: '2026-08-01', to: '2026-08-31' })

    await open(user)
    await user.click(dayButton('2026-08-15'))
    await user.click(screen.getByRole('button', { name: 'Tháng sau' }))
    await user.click(screen.getByRole('button', { name: 'Tháng sau' }))
    await user.click(screen.getByRole('button', { name: 'Tháng sau' }))

    expect(dayButton('2026-11-14')).toBeEnabled()
    expect(dayButton('2026-11-15')).toBeDisabled()
  })

  it('disables the days more than 92 days before the first click', async () => {
    const { user } = renderFields()

    await open(user)
    await user.click(dayButton('2026-11-20'))
    await user.click(screen.getByRole('button', { name: 'Tháng trước' }))
    await user.click(screen.getByRole('button', { name: 'Tháng trước' }))

    expect(dayButton('2026-08-21')).toBeEnabled()
    expect(dayButton('2026-08-20')).toBeDisabled()
  })

  it('starts a new range after it was closed in the middle of one', async () => {
    const { setFilters, user } = renderFields()

    await open(user)
    await user.click(dayButton('2026-11-20'))
    await user.keyboard('{Escape}')
    await open(user)
    await user.click(dayButton('2026-11-02'))
    expect(setFilters).not.toHaveBeenCalled()
    await user.click(dayButton('2026-11-04'))

    expect(setFilters).toHaveBeenCalledWith({ from: '2026-11-02', to: '2026-11-04' })
  })
})
