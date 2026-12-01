import React, { useState } from 'react'
import { Link } from 'react-router-dom'
import { useResource } from './useResource'
import { useAssignedTasks } from './useAssignedTasks'
import { projectPath } from './workspaceRoutes.js'
import { priorities, statuses } from './tasks'
import { State } from './ui'

export default function MyTasks({ api }) {
  const assigned = useAssignedTasks(api)
  const workspaces = useResource(api, '/api/workspaces')
  const [filters, setFilters] = useState({})
  const today = new Date().toISOString().slice(0, 10)
  const projects = [...new Map(assigned.data?.map(task => [task.projectId, task.projectName])).entries()]
  function group(task) {
    if (task.status === 'Done') return 'Completed'
    if (!task.dueDate) return 'Unscheduled'
    return task.dueDate < today ? 'Overdue' : task.dueDate === today ? 'Today' : 'Upcoming'
  }
  const visible = assigned.data?.filter(task =>
    (!filters.workspace || String(task.workspaceId ?? 'personal') === filters.workspace) &&
    (!filters.project || String(task.projectId) === filters.project) &&
    (!filters.status || task.status === filters.status) &&
    (!filters.priority || task.priority === filters.priority) &&
    (!filters.date || group(task) === filters.date) &&
    task.title.toLowerCase().includes((filters.search || '').trim().toLowerCase()))
  const groups = ['Overdue', 'Today', 'Upcoming', 'Unscheduled', 'Completed']
  function select(label, name, options) {
    return <label>{label}<select value={filters[name] || ''} onChange={event => setFilters({ ...filters, [name]: event.target.value })}>
      <option value="">All</option>{options.map(([value, text]) => <option key={value} value={value}>{text}</option>)}
    </select></label>
  }
  return <><div className="page-heading"><p className="eyebrow">Assigned work</p><h1>My Tasks</h1></div>
    <div className="panel filters actions"><label>Search<input value={filters.search || ''} onChange={event => setFilters({ ...filters, search: event.target.value })} /></label>
      {select('Workspace', 'workspace', [['personal', 'Personal'], ...(workspaces.data || []).map(item => [item.id, item.name])])}
      {select('Project', 'project', projects)}
      {select('Status', 'status', statuses.map(value => [value, value]))}
      {select('Priority', 'priority', priorities.map(value => [value, value]))}
      {select('Due date', 'date', groups.map(value => [value, value]))}
    </div>
    {workspaces.error && <p role="alert">Workspace filter unavailable: {workspaces.error}</p>}
    {assigned.loading && <State loading>Loading assigned tasks…</State>}
    {assigned.error && <div><p role="alert">{assigned.error}</p><button className="secondary" onClick={assigned.retry}>Retry assigned tasks</button></div>}
    {visible?.length === 0 && <State>No assigned tasks match these filters.</State>}
    {visible?.length > 0 && <p>{visible.filter(task => task.status === 'Done').length} of {visible.length} matching tasks completed</p>}
    {groups.map(label => {
      const tasks = visible?.filter(task => group(task) === label)
      return tasks?.length > 0 && <section className="panel upcoming-panel" key={label}><h2>{label} <span className="count">{tasks.length}</span></h2>
        <ul className="report-list">{tasks.map(task => <li key={task.id}>
          <div><Link to={projectPath(task.projectId, task.workspaceId, '?task=' + task.id)}>{task.title}</Link><p className="muted">{task.projectName}</p></div>
          <span>{task.priority} · {task.dueDate || 'No due date'}</span>
        </li>)}</ul></section>
    })}
  </>
}
