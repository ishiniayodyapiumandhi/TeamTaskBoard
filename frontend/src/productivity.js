const dayMs = 86_400_000
export const dateKey = date => date.toISOString().slice(0, 10)
export const addDays = (date, days) => new Date(date.getTime() + days * dayMs)

export function calendarDays(anchor, view) {
  if (view === 'day') return [anchor]
  const first = view === 'month' ? new Date(Date.UTC(anchor.getUTCFullYear(), anchor.getUTCMonth(), 1)) : anchor
  const start = addDays(first, -((first.getUTCDay() + 6) % 7))
  return Array.from({ length: view === 'week' ? 7 : 42 }, (_, index) => addDays(start, index))
}
