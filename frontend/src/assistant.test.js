import { test } from 'node:test'
import assert from 'node:assert/strict'
import { taskRecommendations } from './assistant.js'

test('empty assignments stay empty and undated high-priority work is surfaced', () => {
  assert.deepEqual(taskRecommendations([], '2026-11-30', '2026-12-07'), [])
  const [task] = taskRecommendations([{ id: 1, status: 'To Do', priority: 'High', dueDate: null }],
    '2026-11-30', '2026-12-07')
  assert.equal(task.reason, 'High priority')
})

test('recommends unfinished overdue and near-term tasks without mutating inputs', () => {
  const tasks = [
    { id: 1, status: 'To Do', priority: 'Low', dueDate: '2026-11-30' },
    { id: 2, status: 'Done', priority: 'Low', dueDate: '2026-11-29' },
    { id: 3, status: 'In Progress', priority: 'Medium', dueDate: '2026-12-07' },
    { id: 4, status: 'To Do', priority: 'Low', dueDate: null },
    { id: 5, status: 'To Do', priority: 'Low', dueDate: '2026-12-08' },
  ]
  assert.deepEqual(taskRecommendations(tasks, '2026-11-30', '2026-12-07')
    .map(({ id, suggestedPriority }) => [id, suggestedPriority]), [[1, 'High'], [3, 'Medium']])
  assert.equal(tasks[0].priority, 'Low')
})
