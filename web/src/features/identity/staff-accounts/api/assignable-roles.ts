import { queryOptions } from '@tanstack/react-query'
import type { StaffRoleDto } from '@/lib/api/generated/model'
import {
  getApiV1AdminStaffAssignableRoles,
  getGetApiV1AdminStaffAssignableRolesQueryKey,
} from '@/lib/api/generated/staff/staff'

// The largest page the endpoint serves (`pageSize` 1 to 100).
const PAGE_SIZE = 100

/**
 * The roles the user may give (R-SEC-12, DEC-160), in the API's order, every page of GET
 * /api/v1/admin/staff/assignable-roles read one after another until `totalCount` is reached, so that the roles field
 * never leaves one out. Its key is the generated key of the first page.
 */
export function assignableRolesQuery() {
  return queryOptions({
    queryKey: getGetApiV1AdminStaffAssignableRolesQueryKey({ pageSize: PAGE_SIZE }),
    queryFn: async ({ signal }) => {
      const roles: StaffRoleDto[] = []
      for (let page = 1; ; page++) {
        const answer = await getApiV1AdminStaffAssignableRoles(
          { page, pageSize: PAGE_SIZE },
          { signal },
        )
        roles.push(...answer.data.items)
        if (answer.data.items.length === 0 || roles.length >= Number(answer.data.totalCount)) {
          return roles
        }
      }
    },
  })
}
