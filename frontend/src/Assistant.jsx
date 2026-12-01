import React from 'react'
import { Link } from 'react-router-dom'
import { useAssignedTasks } from './useAssignedTasks'
import { addDays, dateKey } from './productivity'
import { taskRecommendations } from './assistant.js'
import ProjectProgress from './ProjectProgress.jsx'
import { State } from './ui'

export default function Assistant({ api }) {
  const tasks = useAssignedTasks(api)
  const now = new Date()
  const items = tasks.data && taskRecommendations(tasks.data, dateKey(now), dateKey(addDays(now, 7)))
  return <><div className="page-heading"><p className="eyebrow">Rule-based · UTC dates</p><h1>Task assistant</h1>
    <p className="muted">Suggestions use your assigned tasks. No AI provider is connected and nothing is changed automatically.</p></div>
    <section className="panel"><h2>Upcoming and overdue work</h2>
      {tasks.loading && <State loading>Checking assigned tasks…</State>}
      {tasks.error && <div><p role="alert">{tasks.error}</p><button className="secondary" onClick={tasks.retry}>Retry assigned tasks</button></div>}
      {tasks.data?.length === 0 && <State>No accessible tasks are assigned to you.</State>}
      {tasks.data?.length > 0 && items?.length === 0 && <State>No unfinished tasks are overdue, due soon, or high priority.</State>}
      {items?.length > 0 && <ul className="report-list">{items.map(task => <li key={task.id}>
        <Link to={'/projects/' + task.projectId + '?task=' + task.id}>{task.title}</Link>
        <span>{task.reason} · {task.dueDate || 'No due date'} · Suggested priority: {task.suggestedPriority}</span>
      </li>)}</ul>}
    </section><ProjectProgress api={api} /></>
}
