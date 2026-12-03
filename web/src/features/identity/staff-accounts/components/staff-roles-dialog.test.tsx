import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { StaffDto } from '@/lib/api/generated/model'
import { ADMIN_ID, body, calls, manager, refused, renderAccount } from './staff-account.fixtures'

// The action "Sửa vai trò" of SCR-STF-03 and its dialog (docs/screens/SCR-STF-03.md; STF-11, R-USR-20, R-SEC-01,
// R-SEC-02, R-SEC-12, DEC-160): who sees it, the roles it offers and ticks, what it sends, where each answer shows, and
// the opening by `?edit=roles` from SCR-STF-01.

const api = vi.hoisted(() => ({ fetch: vi.fn() }))
vi.mock('@/lib/api/api', () => ({ apiFetch: api.fetch }))
vi.mock('@/lib/auth/session', () => ({}))
const toast = vi.hoisted(() => ({ error: vi.fn(), success: vi.fn() }))
vi.mock('sonner', () => ({ toast }))
const nav = vi.hoisted(() => ({ query: '', replace: vi.fn() }))
vi.mock('next/navigation', () => ({
  useRouter: () => ({ push: vi.fn(), replace: nav.replace }),
  usePathname: () => '/admin/staff/x',
  useSearchParams: () => new URLSearchParams(nav.query),
}))

const EDITOR = ['staff.read', 'staff.update']
const ROLES = '/api/v1/admin/staff/assignable-roles?page=1&pageSize=100'
const PUT = `PUT /api/v1/admin/staff/${manager.id}/roles`
const STORE_MANAGER = manager.roles[0]
const CASHIER = { id: '0199a000-0000-7000-8000-000000000004', name: 'Cashier' }

/** The account answers `account` with its version, the assignable roles `roles`, PUT `put`. */
function answer(account: StaffDto, put?: unknown, roles = [STORE_MANAGER, CASHIER]) {
  api.fetch.mockImplementation(async (url: string, init?: RequestInit) => {
    if (url === ROLES) {
      return {
        data: { items: roles, page: 1, pageSize: 100, totalCount: roles.length },
        status: 200,
        headers: new Headers(),
      }
    }
    if (init?.method === 'PUT') {
      if (put instanceof Error) throw put
      return { data: put, status: 200, headers: new Headers({ ETag: '"9"' }) }
    }
    return { data: account, status: 200, headers: new Headers({ ETag: '"7"' }) }
  })
}

const dialog = () => screen.getByRole('dialog', { name: 'Sửa vai trò' })
const box = (name: string) => within(dialog()).getByRole('checkbox', { name })
const save = () => userEvent.click(within(dialog()).getByRole('button', { name: 'Lưu' }))
const editButton = () => screen.queryByRole('button', { name: 'Sửa vai trò' })

async function open() {
  await userEvent.click(await screen.findByRole('button', { name: 'Sửa vai trò' }))
  await within(dialog()).findByRole('checkbox', { name: 'Cashier' })
}

beforeEach(() => {
  vi.resetAllMocks()
  nav.query = ''
  answer(manager)
})

describe('who sees "Sửa vai trò"', () => {
  it.each(['ACTIVE', 'PENDING'] as const)(
    'R_USR_20 shows it with staff.update on a %s account',
    async (status) => {
      answer({ ...manager, status })
      renderAccount(manager.id, EDITOR)

      expect(await screen.findByRole('button', { name: 'Sửa vai trò' })).toBeVisible()
    },
  )

  it('R_USR_20 hides it on a disabled account, the user own account and without staff.update', async () => {
    answer({ ...manager, status: 'DISABLED' })
    renderAccount(manager.id, EDITOR)
    await screen.findByRole('heading', { name: manager.name })
    expect(editButton()).not.toBeInTheDocument()
    cleanup()

    answer({ ...manager, id: ADMIN_ID })
    renderAccount(ADMIN_ID, EDITOR)
    await screen.findByRole('heading', { name: manager.name })
    expect(editButton()).not.toBeInTheDocument()
    cleanup()

    answer(manager)
    renderAccount(manager.id, ['staff.read', 'staff.disable'])
    await screen.findByRole('heading', { name: manager.name })
    expect(editButton()).not.toBeInTheDocument()
  })

  it('shows the username first in the card "Tài khoản"', async () => {
    renderAccount(manager.id, EDITOR)
    const card = await screen.findByRole('region', { name: 'Tài khoản' })

    expect(within(card).getByRole('definition', { name: 'Tên đăng nhập' })).toHaveTextContent(
      manager.username,
    )
  })
})

describe('the dialog "Sửa vai trò"', () => {
  it('R_SEC_12 offers the roles the user may give with the account roles ticked, and sends the whole set', async () => {
    const changed = { ...manager, roles: [STORE_MANAGER, CASHIER] }
    answer(manager, changed)
    renderAccount(manager.id, EDITOR)
    await open()
    expect(box('Store Manager')).toBeChecked()
    expect(box('Cashier')).not.toBeChecked()

    await userEvent.click(box('Cashier'))
    await save()

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(toast.success).toHaveBeenCalledWith('Đã cập nhật vai trò.')
    expect(calls(api.fetch)).toContain(PUT)
    const put = calls(api.fetch).indexOf(PUT)
    expect(body(api.fetch, put)).toEqual({ roleIds: [STORE_MANAGER.id, CASHIER.id] })
    expect(
      api.fetch.mock.calls.find(([, init]) => init?.method === 'PUT')?.[1].headers,
    ).toMatchObject({
      'If-Match': '"7"',
    })
    const card = screen.getByRole('region', { name: 'Tài khoản' })
    expect(await within(card).findByText('Cashier')).toBeVisible()
  })

  it('R_SEC_01 refuses no role ticked under the group and focuses its first box', async () => {
    renderAccount(manager.id, EDITOR)
    await open()

    await userEvent.click(box('Store Manager'))
    await save()

    expect(await within(dialog()).findByText('Vui lòng chọn ít nhất một vai trò.')).toBeVisible()
    expect(box('Store Manager')).toHaveFocus()
    expect(calls(api.fetch)).not.toContain(PUT)
  })

  it('R_SEC_02 shows a 409 on the roles under the group and stays open with what was ticked', async () => {
    const detail = 'Thay đổi này sẽ không còn quản trị viên nào đang hoạt động.'
    answer(
      manager,
      refused(409, {
        type: '/problems/last-admin-role',
        detail,
        errors: [{ pointer: '#/roleIds', code: 'LAST_ADMIN_ROLE', detail }],
      }),
    )
    renderAccount(manager.id, EDITOR)
    await open()
    await userEvent.click(box('Cashier'))

    await save()

    expect(await within(dialog()).findByText(detail)).toBeVisible()
    expect(box('Cashier')).toBeChecked()
    expect(toast.error).not.toHaveBeenCalled()
  })

  it('says when the user may give no role, and keeps "Lưu" disabled', async () => {
    answer(manager, undefined, [])
    renderAccount(manager.id, EDITOR)
    await userEvent.click(await screen.findByRole('button', { name: 'Sửa vai trò' }))

    expect(await within(dialog()).findByText('Bạn chưa được phép gán vai trò nào.')).toBeVisible()
    expect(within(dialog()).getByRole('button', { name: 'Lưu' })).toBeDisabled()
  })

  it('opens at once with ?edit=roles, then drops the query without a new history entry', async () => {
    nav.query = 'edit=roles&from=2026-10-01'
    renderAccount(manager.id, EDITOR)

    expect(await screen.findByRole('dialog', { name: 'Sửa vai trò' })).toBeVisible()
    expect(nav.replace).toHaveBeenCalledWith('/admin/staff/x?from=2026-10-01', { scroll: false })
  })

  it('only shows the page with ?edit=roles when the user may not edit the roles, and drops the query', async () => {
    nav.query = 'edit=roles'
    renderAccount(manager.id, ['staff.read'])
    await screen.findByRole('heading', { name: manager.name })

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    await waitFor(() =>
      expect(nav.replace).toHaveBeenCalledWith('/admin/staff/x', { scroll: false }),
    )
  })

  it('drops ?edit=roles on a disabled account, so that a later restore never opens the dialog', async () => {
    nav.query = 'edit=roles'
    answer({ ...manager, status: 'DISABLED' })
    renderAccount(manager.id, EDITOR)
    await screen.findByRole('heading', { name: manager.name })

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    await waitFor(() =>
      expect(nav.replace).toHaveBeenCalledWith('/admin/staff/x', { scroll: false }),
    )
  })
})
