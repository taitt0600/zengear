import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { StaffDto } from '@/lib/api/generated/model'
import { ADMIN_ID, body, calls, manager, refused, renderAccount } from './staff-account.fixtures'

// The action "Cập nhật thông tin" of SCR-STF-03 and its sheet (docs/screens/SCR-STF-03.md; STF-11, R-USR-20, R-USR-24,
// DEC-132): who sees it, what it sends with which version, and where each answer of the API shows.

const api = vi.hoisted(() => ({ fetch: vi.fn() }))
vi.mock('@/lib/api/api', () => ({ apiFetch: api.fetch }))
vi.mock('@/lib/auth/session', () => ({}))
const toast = vi.hoisted(() => ({ error: vi.fn(), success: vi.fn() }))
vi.mock('sonner', () => ({ toast }))
vi.mock('next/navigation', () => ({
  useRouter: () => ({ push: vi.fn(), replace: vi.fn() }),
  usePathname: () => '/admin/staff/x',
  useSearchParams: () => new URLSearchParams(),
}))
vi.mock('../utils/staff-account', async (original) => ({
  ...(await original<typeof import('../utils/staff-account')>()),
  todayInVietnam: () => '2026-11-05',
}))

const EDITOR = ['staff.read', 'staff.update']
const GET = `GET /api/v1/admin/staff/${manager.id}`
const PATCH = `PATCH /api/v1/admin/staff/${manager.id}`
const UNKNOWN = 'Đã có lỗi xảy ra. Vui lòng thử lại.'

/** An answer of the account with its version. */
const loaded = (account: StaffDto, etag = '"7"') => ({
  data: account,
  status: 200,
  headers: new Headers({ ETag: etag }),
})

const sheet = () => screen.getByRole('dialog', { name: 'Cập nhật thông tin nhân viên' })
const field = (name: string | RegExp) => within(sheet()).getByRole('textbox', { name })
const save = () => userEvent.click(within(sheet()).getByRole('button', { name: 'Lưu' }))

async function open() {
  await userEvent.click(await screen.findByRole('button', { name: 'Cập nhật thông tin' }))
  return sheet()
}

beforeEach(() => {
  vi.resetAllMocks()
  api.fetch.mockResolvedValue(loaded({ ...manager, workPhone: '0901234567' }))
})

describe('who sees "Cập nhật thông tin"', () => {
  it.each(['ACTIVE', 'PENDING', 'DISABLED'] as const)(
    'R_USR_20 shows it with staff.update on a %s account',
    async (status) => {
      api.fetch.mockResolvedValue(loaded({ ...manager, status }))
      renderAccount(manager.id, EDITOR)

      expect(await screen.findByRole('button', { name: 'Cập nhật thông tin' })).toBeVisible()
    },
  )

  it('hides it without staff.update, on the user own account and on an anonymized one', async () => {
    renderAccount(manager.id, ['staff.read'])
    await screen.findByRole('heading', { name: manager.name })
    expect(screen.queryByRole('button', { name: 'Cập nhật thông tin' })).not.toBeInTheDocument()
    cleanup()

    api.fetch.mockResolvedValue(loaded({ ...manager, id: ADMIN_ID }))
    renderAccount(ADMIN_ID, EDITOR)
    await screen.findByRole('heading', { name: manager.name })
    expect(screen.queryByRole('button', { name: 'Cập nhật thông tin' })).not.toBeInTheDocument()
    cleanup()

    api.fetch.mockResolvedValue(loaded({ ...manager, status: 'ANONYMIZED' }))
    renderAccount(manager.id, EDITOR)
    await screen.findByRole('heading', { name: manager.name })
    expect(screen.queryByRole('button', { name: 'Cập nhật thông tin' })).not.toBeInTheDocument()
  })
})

describe('the sheet "Cập nhật thông tin"', () => {
  it('R_USR_20 opens filled with the account, sends the change with its version, then shows the answer', async () => {
    renderAccount(manager.id, EDITOR)
    await open()
    expect(field(/Họ tên/)).toHaveValue(manager.name)
    expect(field('SĐT công việc')).toHaveValue('0901234567')
    expect(within(sheet()).getByRole('button', { name: /Ngày vào làm/ })).toHaveTextContent(
      '01/10/2026',
    )
    expect(within(sheet()).queryByRole('textbox', { name: /Mã nhân viên/ })).not.toBeInTheDocument()
    const renamed = { ...manager, name: 'Lê Thu Hằng', workPhone: null }
    api.fetch.mockResolvedValue(loaded(renamed, '"8"'))

    await userEvent.clear(field(/Họ tên/))
    await userEvent.type(field(/Họ tên/), '  Lê Thu Hằng ')
    await userEvent.clear(field('SĐT công việc'))
    await save()

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(toast.success).toHaveBeenCalledWith('Đã cập nhật thông tin.')
    expect(calls(api.fetch).slice(0, 2)).toEqual([GET, PATCH])
    expect(body(api.fetch, 1)).toEqual({
      name: 'Lê Thu Hằng',
      workPhone: null,
      joinedDate: '2026-10-01',
    })
    expect(api.fetch.mock.calls[1][1].headers).toMatchObject({ 'If-Match': '"7"' })
    expect(await screen.findByRole('heading', { name: 'Lê Thu Hằng' })).toBeVisible()
  })

  it('checks the name and the phone before sending, as on SCR-STF-02', async () => {
    renderAccount(manager.id, EDITOR)
    await open()

    await userEvent.clear(field(/Họ tên/))
    await userEvent.clear(field('SĐT công việc'))
    await userEvent.type(field('SĐT công việc'), '12345')
    await save()

    expect(await within(sheet()).findByText('Vui lòng nhập họ tên.')).toBeVisible()
    expect(
      within(sheet()).getByText('SĐT công việc gồm 8 đến 15 chữ số, có thể bắt đầu bằng dấu +.'),
    ).toBeVisible()
    expect(field(/Họ tên/)).toHaveFocus()
    expect(calls(api.fetch)).toEqual([GET])
  })

  it('shows "—" for an account without a joined date and focuses the first invalid field', async () => {
    api.fetch.mockResolvedValue(loaded({ ...manager, joinedDate: null }))
    renderAccount(manager.id, EDITOR)
    await open()
    const date = within(sheet()).getByRole('button', { name: /Ngày vào làm/ })
    expect(date).toHaveTextContent('—')

    await userEvent.clear(field(/Họ tên/))
    await save()

    expect(await within(sheet()).findByText('Vui lòng chọn ngày vào làm.')).toBeVisible()
    expect(within(sheet()).getByText('Vui lòng nhập họ tên.')).toBeVisible()
    expect(field(/Họ tên/)).toHaveFocus()
    expect(calls(api.fetch)).toEqual([GET])
  })

  it('shows a 400 under its field and stays open', async () => {
    const detail = 'Họ tên phải có ít nhất một chữ cái.'
    renderAccount(manager.id, EDITOR)
    await open()
    api.fetch.mockRejectedValue(
      refused(400, { errors: [{ pointer: '#/name', code: 'NAME_NO_LETTER', detail }] }),
    )

    await save()

    expect(await within(sheet()).findByText(detail)).toBeVisible()
    expect(field(/Họ tên/)).toHaveFocus()
    expect(toast.error).not.toHaveBeenCalled()
  })

  it('R_USR_07 shows a joined date after the left date under the date and stays open', async () => {
    const detail = 'Ngày vào làm không được sau ngày nghỉ việc.'
    renderAccount(manager.id, EDITOR)
    await open()
    api.fetch.mockRejectedValue(
      refused(409, {
        type: '/problems/joined-date-after-left-date',
        detail,
        errors: [{ pointer: '#/joinedDate', code: 'JOINED_DATE_AFTER_LEFT_DATE', detail }],
      }),
    )

    await save()

    expect(await within(sheet()).findByText(detail)).toBeVisible()
    expect(within(sheet()).getByRole('button', { name: /Ngày vào làm/ })).toHaveFocus()
    expect(calls(api.fetch)).toEqual([GET, PATCH])
  })

  it.each([
    [412, '/problems/concurrency-conflict', 'Tài khoản đã thay đổi. Hãy tải lại.'],
    [409, '/problems/own-account-not-editable', 'Bạn không thể sửa tài khoản của chính mình.'],
    [404, undefined, 'Không tìm thấy tài khoản.'],
  ])('shows a %i in a toast, closes and reloads the account', async (status, type, detail) => {
    renderAccount(manager.id, EDITOR)
    await open()
    api.fetch.mockRejectedValueOnce(refused(status, { type, detail }))

    await save()

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(toast.error).toHaveBeenCalledWith(detail)
    await waitFor(() => expect(calls(api.fetch)).toContain(GET))
    expect(calls(api.fetch).filter((call) => call === GET)).toHaveLength(2)
  })

  it('shows a 500 with the web text and stays open with what was entered', async () => {
    renderAccount(manager.id, EDITOR)
    await open()
    await userEvent.type(field(/Họ tên/), ' B')
    api.fetch.mockRejectedValue(refused(500))

    await save()

    await waitFor(() => expect(toast.error).toHaveBeenCalledWith(UNKNOWN))
    expect(field(/Họ tên/)).toHaveValue(`${manager.name} B`)
    expect(calls(api.fetch)).toEqual([GET, PATCH])
  })
})
