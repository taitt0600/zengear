'use client'

import { useInfiniteQuery } from '@tanstack/react-query'
import { usePathname, useRouter, useSearchParams } from 'next/navigation'
import { useMemo, useState } from 'react'
import { staffActivityQuery } from '../api/staff-activity'
import {
  activeFilterCount,
  filtersQuery,
  parseFilters,
  searchBody,
  type ActivityFilters,
} from '../utils/staff-activity'
import { todayInVietnam } from '../utils/staff-account'

/**
 * The state of the activity card of SCR-STF-03 (STF-13): the filters of the URL query, a change of which replaces the
 * URL without a history entry (the hash of the card is kept); POST /api/v1/admin/staff/{id}/activity/search (or
 * /api/v1/admin/me/activity/search for the user's own account) page after page by cursor; the rows of every page
 * loaded, newest first. "Today" is the day the card opened, in Vietnam.
 */
export function useStaffActivity(id: string, own: boolean) {
  const router = useRouter()
  const pathname = usePathname()
  const searchParams = useSearchParams()
  const [today] = useState(todayInVietnam)
  const url = searchParams.toString()
  const filters = useMemo(() => parseFilters(new URLSearchParams(url), today), [url, today])
  const body = useMemo(() => searchBody(filters), [filters])
  const query = useInfiniteQuery(staffActivityQuery(id, own, body))
  const items = useMemo(() => query.data?.pages.flatMap((page) => page.items) ?? [], [query.data])

  const go = (next: ActivityFilters) => {
    const text = filtersQuery(next, today)
    router.replace(`${pathname}${text ? `?${text}` : ''}${window.location.hash}`, { scroll: false })
  }

  return {
    filters,
    today,
    filterCount: activeFilterCount(filters, today),
    setFilters: (changes: Partial<ActivityFilters>) => go({ ...filters, ...changes }),
    clear: () => go(parseFilters(new URLSearchParams(), today)),
    items,
    loading: query.isPending,
    // A failed next page keeps the rows shown: its problem goes under them (loadMoreError), not in place of them.
    error: query.data ? null : query.error,
    retry: () => void query.refetch(),
    retrying: query.isFetching,
    loadMoreError: query.isFetchNextPageError ? query.error : null,
    hasMore: query.hasNextPage,
    loadingMore: query.isFetchingNextPage,
    loadMore: () => void query.fetchNextPage(),
  }
}

export type StaffActivity = ReturnType<typeof useStaffActivity>
