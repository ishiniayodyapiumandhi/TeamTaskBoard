import { test } from 'node:test'
import assert from 'node:assert/strict'
import { percent, reportCsv, summarizeReport } from './reports.js'

test('report distinguishes completed, overdue, due today and undated tasks', () => {
  const tasks = [
    { projectId: 1, status: 'To Do', priority: 'High', dueDate: '2026-11-29' },
    { projectId: 1, status: 'Done', priority: 'Low', dueDate: '2026-11-29' },
    { projectId: 1, status: 'In Progress', priority: 'Medium', dueDate: '2026-11-30' },
    { projectId: 1, status: 'To Do', priority: 'Low', dueDate: null },
  ]
  const report = summarizeReport(tasks, [{ id: 1, name: 'One' }, { id: 2, name: 'Two' }], '2026-11-30')
  assert.equal(report.overdue, 1)
  assert.equal(percent(report.completed, report.total), 25)
  assert.deepEqual(report.deadlines, [{ name: '2026-11-30', value: 1 }])
  assert.equal(report.projects[1].total, 0)
  assert.equal(percent(0, 0), 0)
})

test('CSV escapes quotes and prevents project names from becoming spreadsheet formulas', () => {
  const csv = reportCsv([{ name: '=name("x")', total: 0, completed: 0, overdue: 0 }])
  assert.ok(csv.includes('"\'=name(""x"")"'))
})
