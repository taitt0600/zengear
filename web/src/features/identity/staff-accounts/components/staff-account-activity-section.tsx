'use client'

import { useTranslations } from 'next-intl'
import { useEffect, useRef } from 'react'
import { useCurrentUser } from '@/features/identity/access'
import { useProblemText } from '@/hooks/use-problem-toast'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import {
  Empty,
  EmptyContent,
  EmptyDescription,
  EmptyHeader,
  EmptyTitle,
} from '@/components/ui/empty'
import { Skeleton } from '@/components/ui/skeleton'
import { useStaffAccountState } from '../hooks/staff-account-context'
import { useStaffActivity } from '../hooks/use-staff-activity'
import { StaffActivityFilters } from './staff-activity-filters'
import { StaffActivityFooter } from './staff-activity-footer'
import { StaffActivityProblem } from './staff-activity-problem'
import { StaffActivityRows } from './staff-activity-rows'

/** Whether the user may read the activity of staff accounts: only hides the card, the API still checks (R-SEC-17). */
export function useCanReadStaffActivity(): boolean {
  return useCurrentUser().permissions.includes('staff.activity.read')
}

/**
 * The card "Hoạt động" of SCR-STF-03 (STF-13, gap 10): a `section` the navigation reaches (`#activity`), only for a
 * holder of `staff.activity.read`; Skeleton while the account loads, nothing when it cannot show (the heading says why).
 */
export function StaffAccountActivitySection() {
  const canRead = useCanReadStaffActivity()
  const { account, error, isOwn } = useStaffAccountState()
  if (!canRead || error) return null
  return (
    <section
      id="activity"
      aria-labelledby={account ? 'activity-title' : undefined}
      aria-busy={account ? undefined : true}
      className="scroll-mt-6"
    >
      <Card>
        {account ? <StaffActivityCard id={account.id} own={isOwn} /> : <ActivitySkeleton />}
      </Card>
    </section>
  )
}

const SKELETON_ROWS = [0, 1, 2, 3, 4]

function ActivitySkeleton() {
  return (
    <CardContent className="flex flex-col gap-3">
      {SKELETON_ROWS.map((row) => (
        <Skeleton key={row} className="h-6 w-full" />
      ))}
    </CardContent>
  )
}

/**
 * The card's content for one account: its title and description, the filters, then the events, the Empty, the
 * Skeleton or the failure with "Thử lại". After "Tải thêm" the focus moves to the first row the load added.
 */
function StaffActivityCard({ id, own }: { id: string; own: boolean }) {
  const t = useTranslations()
  const problemText = useProblemText()
  const activity = useStaffActivity(id, own)
  const rows = useRef<HTMLDivElement>(null)
  // The place of the first row "Tải thêm" asked for, until the rows it added are rendered.
  const focusFrom = useRef<number | null>(null)
  const count = activity.items.length

  useEffect(() => {
    const first = focusFrom.current
    if (first === null || count <= first) return
    focusFrom.current = null
    const found =
      rows.current?.querySelectorAll<HTMLElement>(`[data-activity-row="${first}"]`) ?? []
    // Table and list both hold the row; CSS shows one of them.
    const shown = [...found].find((element) => element.getClientRects().length > 0) ?? found[0]
    shown?.focus()
  }, [count])

  const body = () => {
    if (activity.error) {
      return (
        <StaffActivityProblem
          text={problemText(activity.error)}
          retrying={activity.retrying}
          onRetry={activity.retry}
        />
      )
    }
    if (activity.loading) return <ActivitySkeleton />
    if (count === 0) {
      return (
        <Empty className="border border-dashed">
          <EmptyHeader>
            <EmptyTitle>{t('staff.account.activity.empty')}</EmptyTitle>
            <EmptyDescription>{t('staff.account.activity.emptyDescription')}</EmptyDescription>
          </EmptyHeader>
          <EmptyContent>
            <Button variant="outline" onClick={activity.clear}>
              {t('staff.account.activity.clear')}
            </Button>
          </EmptyContent>
        </Empty>
      )
    }
    return (
      <div ref={rows}>
        <StaffActivityRows items={activity.items} />
        <StaffActivityFooter
          count={count}
          hasMore={activity.hasMore}
          loadingMore={activity.loadingMore}
          problem={activity.loadMoreError ? problemText(activity.loadMoreError) : null}
          onLoadMore={() => {
            focusFrom.current = count
            activity.loadMore()
          }}
        />
      </div>
    )
  }

  return (
    <>
      <CardHeader>
        <CardTitle>
          <h2 id="activity-title" tabIndex={-1} className="focus:outline-none">
            {t('staff.account.activity.title')}
          </h2>
        </CardTitle>
        <CardDescription>{t('staff.account.activity.description')}</CardDescription>
      </CardHeader>
      <CardContent className="@container flex flex-col gap-4">
        <StaffActivityFilters activity={activity} />
        {body()}
      </CardContent>
    </>
  )
}
