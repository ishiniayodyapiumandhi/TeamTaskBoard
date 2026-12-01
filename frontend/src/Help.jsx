import React, { useState } from 'react'
import { Link } from 'react-router-dom'
import { useWorkspaceScope } from './workspaceContext'

const topics = [
  ['Create or switch workspaces', 'Use the sidebar selector to create or switch workspaces. Personal Projects are not shared.'],
  ['Invite teammates', 'Open Team Members. When invitations are enabled, an owner or authorized admin can create a private invite link. The recipient must use the matching verified email.'],
  ['Create and assign tasks', 'Open Projects, create a project, then choose Add task on its board. Shared projects accept eligible active members when shared writes are enabled.'],
  ['Use boards and Calendar', 'Move tasks using Edit or drag-and-drop when permitted. Calendar uses UTC due dates; open a task there to inspect or reschedule it.'],
  ['Understand Reports', 'Reports reflect tasks you can access. Date filters use the creation date, not a completion timestamp. CSV exports project aggregates for the current filters.'],
  ['Comments and notifications', 'MySQL comments and inbox notifications depend on server configuration. The task discussion panel and inbox will show availability when configured.'],
  ['Understand workspace roles', 'Owners manage workspace access. Admins have delegated controls, Members collaborate where enabled, and Viewers are read-only. Your role does not grant access to other workspaces.'],
  ['Troubleshoot an error', 'For 401, sign in again. A 404 can indicate an inaccessible resource or an older backend. Check the API is running and look for a trace reference when reporting server errors. Never share tokens or passwords.'],
]

export default function Help() {
  const [search, setSearch] = useState('')
  const scope = useWorkspaceScope()
  const visible = topics.filter(topic => topic.join(' ').toLowerCase().includes(search.trim().toLowerCase()))
  return <><div className="page-heading"><p className="eyebrow">TeamFlow guide</p><h1>Help &amp; support</h1>
    <p className="muted">Find answers and get back to work.</p></div>
    <section className="panel"><label>Search help topics<input type="search" value={search} onChange={event => setSearch(event.target.value)} /></label>
      <div className="actions"><Link to={scope + '/projects'}>Open projects</Link><Link to={scope + '/calendar'}>Open calendar</Link>
        <Link to={scope + '/reports'}>Open reports</Link></div></section>
    {!visible.length && <p role="status">No matching help topics.</p>}
    {visible.map(([title, content]) => <details className="panel upcoming-panel" key={title}><summary>{title}</summary><p>{content}</p></details>)}
  </>
}
