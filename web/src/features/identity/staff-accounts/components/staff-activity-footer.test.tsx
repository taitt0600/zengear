import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { StaffActivityFooter } from './staff-activity-footer'
import { StaffActivityProblem } from './staff-activity-problem'

// The buttons under the events of the activity card (SCR-STF-03, STF-13): "Tải thêm" and "Thử lại" are disabled with a
// spinner while their load runs, and enabled without one otherwise.

const spinner = (button: HTMLElement) => button.querySelector('svg.lucide-loader-circle')

describe('the activity footer', () => {
  it.each([true, false])(
    'shows "Tải thêm" with a spinner only while loading (loading: %s)',
    (loadingMore) => {
      renderWithProviders(
        <StaffActivityFooter
          count={50}
          hasMore
          loadingMore={loadingMore}
          onLoadMore={vi.fn()}
          problem={null}
        />,
      )

      const button = screen.getByRole('button', { name: 'Tải thêm' })
      expect(button).toHaveProperty('disabled', loadingMore)
      expect(spinner(button) !== null).toBe(loadingMore)
    },
  )
})

describe('the activity problem', () => {
  it('offers "Thử lại" without a spinner by default', () => {
    renderWithProviders(<StaffActivityProblem text="Đã có lỗi xảy ra." onRetry={vi.fn()} />)

    const button = screen.getByRole('button', { name: 'Thử lại' })
    expect(button).toBeEnabled()
    expect(spinner(button)).toBeNull()
  })

  it('disables "Thử lại" with a spinner while the load runs again', () => {
    renderWithProviders(
      <StaffActivityProblem text="Đã có lỗi xảy ra." retrying onRetry={vi.fn()} />,
    )

    const button = screen.getByRole('button', { name: 'Thử lại' })
    expect(button).toBeDisabled()
    expect(spinner(button)).not.toBeNull()
  })
})
