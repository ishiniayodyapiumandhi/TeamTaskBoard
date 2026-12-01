export function workspacePath(id, section = '') {
  return '/workspaces/' + id + (section ? '/' + section : '')
}

export function selectedWorkspace(path, workspaces, saved) {
  if (!workspaces) return ''
  if (/^\/projects(?:\/|$)/.test(path)) return ''
  const explicit = path.match(/^\/workspaces\/(\d+)(?:\/|$)/)?.[1]
  const id = explicit ?? saved
  return workspaces.some(workspace => String(workspace.id) === id) ? id : ''
}

export function projectPath(projectId, workspaceId, suffix = '') {
  return (workspaceId ? workspacePath(workspaceId) : '') + '/projects/' + projectId + suffix
}
