import { infiniteQueryOptions } from '@tanstack/react-query'
import type { ActivitySearchRequest } from '@/lib/api/generated/model'
import {
  getPostApiV1AdminMeActivitySearchUrl,
  postApiV1AdminMeActivitySearch,
} from '@/lib/api/generated/me-activity/me-activity'
import {
  getPostApiV1AdminStaffIdActivitySearchUrl,
  postApiV1AdminStaffIdActivitySearch,
} from '@/lib/api/generated/staff-activity/staff-activity'

/**
 * The activity of a staff account (STF-13), page after page by cursor (DEC-134 (2)): the generated POST of the search,
 * which Orval gives as a mutation only, read as an infinite query. The user's own account is read through `/me`, as
 * R-SEC-17 says, since their own role may be outside the roles they manage (R-SEC-12). Its key is the generated URL
 * and the body of the first page, so that each set of filters is its own list; each page sends the `nextCursor` of
 * the one before as `cursor`, and a null `nextCursor` ends the list.
 */
export function staffActivityQuery(id: string, own: boolean, body: ActivitySearchRequest) {
  return infiniteQueryOptions({
    queryKey: [
      own ? getPostApiV1AdminMeActivitySearchUrl() : getPostApiV1AdminStaffIdActivitySearchUrl(id),
      body,
    ] as const,
    queryFn: async ({ pageParam, signal }) => {
      const page = { ...body, cursor: pageParam }
      const answer = own
        ? await postApiV1AdminMeActivitySearch(page, { signal })
        : await postApiV1AdminStaffIdActivitySearch(id, page, { signal })
      return answer.data
    },
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
}
