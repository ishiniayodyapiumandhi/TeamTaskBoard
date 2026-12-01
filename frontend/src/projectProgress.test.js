import { test } from 'node:test'
import assert from 'node:assert/strict'
import { completionPercent, summarizeProjects } from './projectProgress.js'

test('summarizes completed and pending tasks across owned projects', () => {
  assert.deepEqual(summarizeProjects([{ totalTasks: 5, completedTasks: 2 },
    { totalTasks: 3, completedTasks: 3 }]), { completed: 5, pending: 3 })
  assert.deepEqual(summarizeProjects([]), { completed: 0, pending: 0 })
})

test('calculates completion without dividing by zero', () => {
  assert.equal(completionPercent({ totalTasks: 0, completedTasks: 0 }), 0)
  assert.equal(completionPercent({ totalTasks: 3, completedTasks: 2 }), 67)
})
