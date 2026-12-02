import { describe, expect, it } from 'vitest'
import { ActivityAction } from '@/lib/api/generated/model'
import {
  ACTION_KEYS,
  activeFilterCount,
  addDays,
  defaultFilters,
  filtersQuery,
  parseFilters,
  rangeAllowed,
  searchBody,
} from './staff-activity'

// The filters of the activity card of SCR-STF-03 (STF-13, DEC-134 (2)): days of Vietnam in the URL, instants in the
// request, a range always set and at most 92 days.

const TODAY = '2026-12-02'
const params = (query: string) => new URLSearchParams(query)

describe('the activity filters', () => {
  it('default to the last 30 days, every action, area and scope', () => {
    expect(defaultFilters(TODAY)).toEqual({ from: '2026-11-03', to: '2026-12-02', scope: 'all' })
    expect(parseFilters(params(''), TODAY)).toEqual(defaultFilters(TODAY))
  })

  it('send the start of the first day and of the day after the last, in Vietnam', () => {
    expect(searchBody({ from: '2026-11-01', to: '2026-11-30', scope: 'on' })).toEqual({
      from: '2026-10-31T17:00:00.000Z',
      to: '2026-11-30T17:00:00.000Z',
      actions: null,
      areas: null,
      scope: 'on',
      pageSize: 50,
    })
  })

  it('send one action and one area as lists', () => {
    const body = searchBody({ ...defaultFilters(TODAY), action: 'staff.disabled', area: 'staff' })

    expect(body.actions).toEqual(['staff.disabled'])
    expect(body.areas).toEqual(['staff'])
  })

  it('read the range, action, area and scope of the URL', () => {
    expect(
      parseFilters(
        params('from=2026-10-01&to=2026-10-31&action=role.deleted&area=role&scope=by'),
        TODAY,
      ),
    ).toEqual({
      from: '2026-10-01',
      to: '2026-10-31',
      action: 'role.deleted',
      area: 'role',
      scope: 'by',
    })
  })

  it.each([
    ['from=2026-10-31&to=2026-10-01', 'a range that ends before it starts'],
    ['from=2026-01-01&to=2026-12-01', 'a range longer than 92 days'],
    ['from=2026-02-30&to=2026-03-01', 'a day that does not exist'],
    ['from=2026-10-01', 'a range without its end'],
    ['from=01/10/2026&to=31/10/2026', 'another date format'],
  ])('drop %s (%s) for the default range', (query) => {
    const filters = parseFilters(params(query), TODAY)

    expect([filters.from, filters.to]).toEqual(['2026-11-03', TODAY])
  })

  it('drop an action, area or scope the API does not know', () => {
    expect(parseFilters(params('action=order.created&area=sales&scope=x'), TODAY)).toEqual(
      defaultFilters(TODAY),
    )
  })

  it('allow a range of 92 days at most, one day included', () => {
    expect(rangeAllowed('2026-09-01', addDays('2026-09-01', 91))).toBe(true)
    expect(rangeAllowed('2026-09-01', addDays('2026-09-01', 92))).toBe(false)
    expect(rangeAllowed(TODAY, TODAY)).toBe(true)
  })

  it('count across a change of month and year', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01')
    expect(addDays('2027-03-01', -1)).toBe('2027-02-28')
  })

  it('write only what differs from the default in the URL, and count it', () => {
    const changed = {
      from: '2026-10-01',
      to: '2026-10-31',
      action: 'auth.sign_in',
      scope: 'on',
    } as const

    expect(filtersQuery(defaultFilters(TODAY), TODAY)).toBe('')
    expect(filtersQuery(changed, TODAY)).toBe(
      'from=2026-10-01&to=2026-10-31&action=auth.sign_in&scope=on',
    )
    expect(activeFilterCount(defaultFilters(TODAY), TODAY)).toBe(0)
    expect(activeFilterCount(changed, TODAY)).toBe(3)
  })

  it('name every action the API sends', () => {
    expect(Object.keys(ACTION_KEYS).sort()).toEqual(Object.values(ActivityAction).sort())
  })
})
