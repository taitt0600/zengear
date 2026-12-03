import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { StaffActivityDto, StaffActivityPageDto } from '@/lib/api/generated/model'
import {
  ADMIN_ID,
  body,
  calls,
  manager,
  ok,
  refused,
  renderAccount,
} from './staff-account.fixtures'

// The card "Hoạt động" of SCR-STF-03 (STF-13, R-SEC-17, DEC-134 (2), DEC-158 (5)): the events of the account, newest
// first, page after page by cursor, filtered by the URL query, only for a holder of staff.activity.read.

const api = vi.hoisted(() => ({ fetch: vi.fn() }))
vi.mock('@/lib/api/api', () => ({ apiFetch: api.fetch }))
vi.mock('@/lib/auth/session', () => ({}))
vi.mock('sonner', () => ({ toast: { error: vi.fn(), success: vi.fn() } }))
const nav = vi.hoisted(() => ({ query: '', replace: vi.fn() }))
vi.mock('next/navigation', () => ({
  useRouter: () => ({ push: vi.fn(), replace: nav.replace }),
  usePathname: () => '/admin/staff/x',
  useSearchParams: () => new URLSearchParams(nav.query),
}))

const SEARCH = `POST /api/v1/admin/staff/${manager.id}/activity/search`
const READER = ['staff.read', 'staff.activity.read']

const event = (n: number, changes: Partial<StaffActivityDto> = {}): StaffActivityDto => ({
  id: `0199b000-0000-7000-8000-${String(n).padStart(12, '0')}`,
  occurredAt: '2026-11-30T03:05:00Z',
  action: 'staff.disabled',
  area: 'staff',
  target: { type: 'user', display: 'self', id: manager.id, name: null },
  ...changes,
})

const page = (
  items: StaffActivityDto[],
  nextCursor: string | null = null,
): StaffActivityPageDto => ({
  items,
  nextCursor,
})

/** The account for its GET, then the pages of the search in order. */
function answer(...pages: (StaffActivityPageDto | Error)[]) {
  api.fetch.mockImplementation(async (url: string, init?: RequestInit) => {
    if (init?.method !== 'POST') return ok(manager)
    const next = pages.length > 1 ? pages.shift()! : pages[0]
    if (next instanceof Error) throw next
    return ok(next)
  })
}

const card = () => screen.findByRole('region', { name: 'Hoạt động' })
const table = async () =>
  within(await card()).findByRole('table', { name: 'Hoạt động của tài khoản' })

beforeEach(() => {
  vi.resetAllMocks()
  nav.query = ''
})

describe('the activity card', () => {
  it('shows the events of the last 30 days newest first, with its link in the navigation', async () => {
    answer(page([event(1)]))
    renderAccount(manager.id, READER)

    const rows = within(await table()).getAllByRole('row')
    expect(rows[1]).toHaveTextContent('30/11/2026 10:05Khóa tài khoảnTài khoản nàyNhân viên')
    expect(
      screen.getByText(
        'Việc nhân viên đã làm trong hệ thống và những thay đổi trên tài khoản này, mới nhất trước.',
      ),
    ).toBeVisible()
    expect(
      within(screen.getByRole('navigation', { name: 'Trên trang này' })).getByRole('link', {
        name: 'Hoạt động',
      }),
    ).toHaveAttribute('href', '#activity')
    const sent = body(api.fetch, calls(api.fetch).indexOf(SEARCH))
    expect(sent).toMatchObject({ scope: 'all', actions: null, areas: null, pageSize: 50 })
    expect(sent.from).toMatch(/T17:00:00\.000Z$/)
    expect((Date.parse(sent.to) - Date.parse(sent.from)) / 86_400_000).toBe(30)
  })

  it("reads the user's own account through /me, whose role may be outside the user's scope (R-SEC-17)", async () => {
    api.fetch.mockImplementation(async (_url: string, init?: RequestInit) =>
      ok(init?.method === 'POST' ? page([event(1)]) : { ...manager, id: ADMIN_ID }),
    )
    renderAccount(ADMIN_ID, READER)

    expect(within(await table()).getAllByRole('row')[1]).toHaveTextContent('Tài khoản này')
    expect(calls(api.fetch)).toContain('POST /api/v1/admin/me/activity/search')
    expect(calls(api.fetch)).not.toContain(`POST /api/v1/admin/staff/${ADMIN_ID}/activity/search`)
  })

  it('shows the events in the list of a narrow card too, under the column names of the table', async () => {
    answer(page([event(1), event(2, { action: 'auth.sign_in', area: 'auth', target: null })]))
    renderAccount(manager.id, READER)

    const headers = within(await table())
      .getAllByRole('columnheader')
      .map((header) => header.textContent)
    expect(headers).toEqual(['Thời gian', 'Hoạt động', 'Đối tượng', 'Khu vực'])
    const items = within(
      within(await card()).getByRole('list', { name: 'Hoạt động của tài khoản' }),
    ).getAllByRole('listitem')
    expect(items.map((item) => item.textContent)).toEqual([
      'Khóa tài khoản · Tài khoản này30/11/2026 10:05 · Nhân viên',
      'Đăng nhập · —30/11/2026 10:05 · Đăng nhập',
    ])
    expect(items[1]).toHaveAttribute('tabindex', '-1')
    expect(items[1]).toHaveAttribute('data-activity-row', '1')
    expect(within(await table()).getAllByRole('row')[1]).toHaveAttribute('tabindex', '-1')
    expect(within(await card()).getByRole('heading', { name: 'Hoạt động' })).toHaveAttribute(
      'tabindex',
      '-1',
    )
  })

  it('shows rows of Skeleton while the first page loads', async () => {
    let search: () => void = () => {}
    api.fetch.mockImplementation(async (_url: string, init?: RequestInit) => {
      if (init?.method !== 'POST') return ok(manager)
      await new Promise<void>((resolve) => (search = resolve))
      return ok(page([event(1)]))
    })
    renderAccount(manager.id, READER)

    const loading = await card()
    expect(loading.querySelectorAll('[data-slot="skeleton"]').length).toBeGreaterThan(0)
    expect(within(loading).queryByRole('table')).not.toBeInTheDocument()
    search()
    expect(await table()).toBeInTheDocument()
    expect((await card()).querySelector('[data-slot="skeleton"]')).toBeNull()
  })

  it('marks the card busy while the account loads', async () => {
    api.fetch.mockImplementation(() => new Promise(() => {}))
    renderAccount(manager.id, READER)

    await waitFor(() =>
      expect(document.getElementById('activity')).toHaveAttribute('aria-busy', 'true'),
    )
  })

  it('opens the filters of a narrow card in a Sheet with its title, description and "Xóa bộ lọc"', async () => {
    nav.query = 'scope=on'
    answer(page([event(1)]))
    renderAccount(manager.id, READER)
    const user = userEvent.setup()

    await user.click(await within(await card()).findByRole('button', { name: 'Bộ lọc (1)' }))

    const sheet = await screen.findByRole('dialog', { name: 'Lọc hoạt động' })
    expect(sheet).toHaveAccessibleDescription(
      'Chọn khoảng thời gian, loại, khu vực và phạm vi hoạt động cần xem.',
    )
    await user.click(within(sheet).getByRole('button', { name: 'Xóa bộ lọc' }))
    expect(nav.replace).toHaveBeenCalledWith('/admin/staff/x', { scroll: false })
  })

  it('is absent, with its link, for a user without staff.activity.read', async () => {
    answer(page([event(1)]))
    renderAccount(manager.id, ['staff.read'])

    await screen.findByRole('region', { name: 'Tài khoản' })
    expect(screen.queryByRole('region', { name: 'Hoạt động' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Hoạt động' })).not.toBeInTheDocument()
    expect(calls(api.fetch)).not.toContain(SEARCH)
  })

  it('shows each target as the API sends it and names an action it does not know', async () => {
    answer(
      page([
        event(1, {
          action: 'staff.restored',
          target: { type: 'user', display: 'named', id: 'u', name: 'Trần Thị B' },
        }),
        event(2, { target: { type: 'user', display: 'hidden', id: null, name: null } }),
        event(3, {
          action: 'role.deleted',
          area: 'role',
          target: { type: 'role', display: 'deleted', id: null, name: 'Ca đêm' },
        }),
        event(4, {
          action: 'role.updated',
          area: 'role',
          target: { type: 'role', display: 'deleted', id: null, name: null },
        }),
        event(5, {
          action: 'staff.rejected',
          target: { type: 'user', display: 'deleted', id: null, name: null },
        }),
        event(6, { action: 'auth.sign_in', area: 'auth', target: null }),
        event(7, { action: 'staff.renamed' as StaffActivityDto['action'] }),
      ]),
    )
    renderAccount(manager.id, READER)

    const cells = within(await table())
      .getAllByRole('row')
      .slice(1)
      .map((row) => within(row).getAllByRole('cell')[2].textContent)
    expect(cells).toEqual([
      'Trần Thị B',
      'Một tài khoản nhân viên',
      'Ca đêm',
      'Vai trò đã xóa',
      'Tài khoản đã xóa',
      '—',
      'Tài khoản này',
    ])
    expect(within(await table()).getByText('Hoạt động khác')).toBeInTheDocument()
  })

  it('appends the next page by cursor and moves the focus to its first row, then says the list is complete', async () => {
    answer(page([event(1), event(2)], 'cursor-2'), page([event(3)]))
    renderAccount(manager.id, READER)
    const user = userEvent.setup()

    await user.click(await within(await card()).findByRole('button', { name: 'Tải thêm' }))

    await waitFor(() =>
      expect(within(screen.getByRole('table')).getAllByRole('row')).toHaveLength(4),
    )
    const searches = calls(api.fetch).flatMap((call, index) => (call === SEARCH ? [index] : []))
    expect(body(api.fetch, searches[1]).cursor).toBe('cursor-2')
    expect(document.activeElement).toHaveAttribute('data-activity-row', '2')
    expect(
      screen.getByText('Đang hiện 3 hoạt động mới nhất trong khoảng đã chọn.'),
    ).toBeInTheDocument()
    expect(screen.getByText('Đã hiện hết hoạt động trong khoảng đã chọn.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Tải thêm' })).not.toBeInTheDocument()
  })

  it('keeps the rows when "Tải thêm" fails, shows its text and loads the next page again on "Thử lại"', async () => {
    answer(
      page([event(1), event(2)], 'cursor-2'),
      refused(500, { type: '/problems/unexpected', detail: 'Đã có lỗi xảy ra.' }),
      page([event(3)]),
    )
    renderAccount(manager.id, READER)
    const user = userEvent.setup()

    await user.click(await within(await card()).findByRole('button', { name: 'Tải thêm' }))

    expect(await within(await card()).findByText('Đã có lỗi xảy ra.')).toBeVisible()
    expect(within(screen.getByRole('table')).getAllByRole('row')).toHaveLength(3)
    await user.click(within(await card()).getByRole('button', { name: 'Thử lại' }))

    await waitFor(() =>
      expect(within(screen.getByRole('table')).getAllByRole('row')).toHaveLength(4),
    )
    const searches = calls(api.fetch).flatMap((call, index) => (call === SEARCH ? [index] : []))
    expect(body(api.fetch, searches[2]).cursor).toBe('cursor-2')
    expect(screen.queryByText('Đã có lỗi xảy ra.')).not.toBeInTheDocument()
  })

  it('says when nothing happened in the range, and clears the filters', async () => {
    nav.query = 'scope=on'
    answer(page([]))
    renderAccount(manager.id, READER)
    const user = userEvent.setup()

    const empty = await within(await card()).findByText(
      'Không có hoạt động nào trong khoảng đã chọn.',
    )
    expect(empty).toBeVisible()
    expect(
      within(await card()).getByText('Thử chọn khoảng thời gian rộng hơn hoặc xóa bộ lọc.'),
    ).toBeVisible()
    // The one of the filter row and the one of the Empty.
    expect(within(await card()).getAllByRole('button', { name: 'Xóa bộ lọc' })).toHaveLength(2)
    await user.click(
      within(await card())
        .getAllByRole('button', { name: 'Xóa bộ lọc' })
        .at(-1)!,
    )

    expect(nav.replace).toHaveBeenCalledWith('/admin/staff/x', { scroll: false })
  })

  it('reads the filters of the URL, counts them and writes a change back', async () => {
    nav.query = 'action=auth.sign_in&scope=on'
    answer(page([event(1)]))
    renderAccount(manager.id, READER)
    const user = userEvent.setup()

    expect(
      await within(await card()).findByRole('button', { name: 'Bộ lọc (2)' }),
    ).toBeInTheDocument()
    expect(body(api.fetch, calls(api.fetch).indexOf(SEARCH))).toMatchObject({
      actions: ['auth.sign_in'],
      scope: 'on',
    })
    await user.click(within(await card()).getAllByRole('radio', { name: 'Do nhân viên làm' })[0])

    expect(nav.replace).toHaveBeenCalledWith('/admin/staff/x?action=auth.sign_in&scope=by', {
      scroll: false,
    })
  })

  it('shows a failed load with its text and loads again on "Thử lại"', async () => {
    answer(
      refused(409, {
        type: '/problems/account-out-of-scope',
        detail: 'Tài khoản nằm ngoài phạm vi quản lý của bạn.',
      }),
      page([event(1)]),
    )
    renderAccount(manager.id, READER)
    const user = userEvent.setup()

    expect(
      await within(await card()).findByText('Tài khoản nằm ngoài phạm vi quản lý của bạn.'),
    ).toBeVisible()
    await user.click(within(await card()).getByRole('button', { name: 'Thử lại' }))

    expect(await table()).toBeInTheDocument()
  })
})
