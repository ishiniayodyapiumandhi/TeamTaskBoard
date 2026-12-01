import { test } from 'node:test'
import assert from 'node:assert/strict'
import { addDays, calendarDays, dateKey } from './productivity.js'

test('month includes complete Monday-start weeks across year boundaries', () => {
  const days = calendarDays(new Date('2026-01-15'), 'month')
  assert.equal(days.length, 42)
  assert.equal(dateKey(days[0]), '2025-12-29')
  assert.equal(dateKey(days[41]), '2026-02-08')
})

test('week and day ranges use UTC dates', () => {
  const anchor = new Date('2026-03-08')
  assert.equal(dateKey(calendarDays(anchor, 'week')[0]), '2026-03-02')
  assert.equal(dateKey(calendarDays(anchor, 'day')[0]), '2026-03-08')
  assert.equal(dateKey(addDays(anchor, 1)), '2026-03-09')
})
