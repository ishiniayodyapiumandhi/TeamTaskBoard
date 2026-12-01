import { test } from 'node:test'
import assert from 'node:assert/strict'
import { projectPath, selectedWorkspace, workspacePath } from './workspaceRoutes.js'

test('explicit workspace routes override saved workspace only when accessible', () => {
  const memberships = [{ id: 2 }, { id: 7 }]
  assert.equal(selectedWorkspace('/workspaces/7/projects/9', memberships, '2'), '7')
  assert.equal(selectedWorkspace('/workspaces/8/calendar', memberships, '2'), '')
  assert.equal(selectedWorkspace('/overview', undefined, '2'), '')
  assert.equal(selectedWorkspace('/overview', memberships, '8'), '')
  assert.equal(selectedWorkspace('/overview', memberships, '2'), '2')
})

test('personal and workspace project paths stay separate and retain task links', () => {
  assert.equal(workspacePath(7, 'projects'), '/workspaces/7/projects')
  assert.equal(projectPath(9, 7, '?task=3'), '/workspaces/7/projects/9?task=3')
  assert.equal(projectPath(9, null), '/projects/9')
  assert.equal(selectedWorkspace('/projects/9', [{ id: 7 }], '7'), '')
})
