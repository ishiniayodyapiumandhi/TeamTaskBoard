import React, { useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { useResource } from './useResource'
import { State } from './ui'
import { addDays, calendarDays, dateKey } from './productivity'

const categories = ['projects', 'tasks', 'workspaces', 'members']
const taskUrl = (projectId, taskId) => '/projects/' + projectId + '?task=' + taskId

function resultUrl(category, row) {
  if (category === 'tasks') return taskUrl(row.parentId, row.id)
  if (category === 'members') return '/workspaces/' + row.parentId + '/members'
  return '/' + category + '/' + row.id
}

export function GlobalSearch({ api }) {
  const navigate = useNavigate()
  const [params, setParams] = useSearchParams()
  const workspaceId = params.get('workspaceId')
  const update = (value, options) => setParams({ ...(workspaceId ? { workspaceId } : {}), ...value }, options)
  const term = params.get('q') || ''
  const category = categories.includes(params.get('category')) ? params.get('category') : 'projects'
  const page = Math.max(1, Math.min(1000, Number.parseInt(params.get('page'), 10) || 1))
  const [settled, setSettled] = useState(term)
  useEffect(() => {
    const timer = setTimeout(() => setSettled(term), 250)
    return () => clearTimeout(timer)
  }, [term])
  const path = settled === term && term.trim().length >= 2 ?
    '/api/search?' + new URLSearchParams({ q: term.trim(), category, page, ...(workspaceId ? { workspaceId } : {}) }) : null
  const result = useResource(api, path)
  const [selection, select] = useState({ path: null, index: -1 })
  const index = selection.path === path ? selection.index : -1
  function navigateResults(event) {
    const items = result.data?.items
    if (!items?.length) return
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault()
      select({ path, index: event.key === 'ArrowDown' ? (index + 1) % items.length :
        index <= 0 ? items.length - 1 : index - 1 })
    } else if (event.key === 'Enter' && items[index]) {
      event.preventDefault()
      navigate(resultUrl(category, items[index]))
    }
  }
  return <><div className="page-heading"><p className="eyebrow">Find your work</p><h1>Search</h1></div>
    <section className="panel"><div className="actions">
      <label>Search term<input type="search" maxLength={120} value={term} onKeyDown={navigateResults}
        aria-describedby="search-keys" onChange={event =>
        update({ q: event.target.value, category }, { replace: true })} /></label>
      <label>Category<select value={category} onChange={event => update({ q: term, category: event.target.value })}>
        {categories.map(item => <option key={item} value={item}>{item[0].toUpperCase() + item.slice(1)}</option>)}
      </select></label></div>
      <p className="muted" id="search-keys">Use arrow keys in the search field to highlight a result, then press Enter to open it.</p>
      <p className="muted">{workspaceId ? 'Searching this workspace. ' : 'Searching all accessible resources.'}
        {workspaceId && <button className="secondary" onClick={() => setParams({ q: term, category })}>Search all</button>}</p>
      {term.trim().length < 2 && <State>Enter at least two characters.</State>}
      {(result.loading || settled !== term && term.trim().length >= 2) && <State loading>Searching…</State>}
      {result.error && <p role="alert">{result.error}</p>}
      {result.data?.items.length === 0 && <State>No matching results.</State>}
      {result.data?.items.length > 0 && <ul className="report-list">{result.data.items.map((row, rowIndex) =>
        <li key={row.id + ':' + row.parentId}><Link aria-current={index === rowIndex ? 'true' : undefined} to={resultUrl(category, row)}>{row.title}</Link>
          {row.parentName && <span className="muted">{row.parentName}</span>}</li>)}</ul>}
      {result.data && (page > 1 || result.data.hasMore) && <div className="actions pagination">
        <button className="secondary" disabled={page === 1} onClick={() => update({ q: term, category, page: page - 1 })}>Previous</button>
        <span>Page {page}</span><button className="secondary" disabled={!result.data.hasMore || page === 1000}
          onClick={() => update({ q: term, category, page: page + 1 })}>Next</button></div>}
    </section></>
}

export function Calendar({ api, workspaceId }) {
  const [anchor, setAnchor] = useState(() => new Date(dateKey(new Date())))
  const [view, setView] = useState('month')
  const [filters, setFilters] = useState({})
  const [editing, setEditing] = useState(null)
  const [revision, refresh] = useState(0)
  const [notice, setNotice] = useState({})
  const [busy, setBusy] = useState(false)
  const projects = useResource(api, workspaceId ? '/api/workspaces/' + workspaceId + '/projects' : '/api/projects')
  const days = calendarDays(anchor, view)
  const range = new URLSearchParams({ from: dateKey(days[0]), through: dateKey(days.at(-1)),
    ...(workspaceId ? { workspaceId } : { personalOnly: true }),
    ...Object.fromEntries(Object.entries(filters).filter(([, value]) => value)) })
  const tasks = useResource(api, '/api/calendar/tasks?' + range, revision)
  const options = useResource(api, editing ? '/api/projects/' + editing.projectId + '/assignment-options' : null)
  const today = dateKey(new Date())
  const upcoming = tasks.data?.filter(task => task.status !== 'Done' && task.dueDate >= today).slice(0, 8)
  function shift(direction) {
    setAnchor(value => view === 'month' ? new Date(Date.UTC(value.getUTCFullYear(), value.getUTCMonth() + direction, 1)) :
      addDays(value, direction * (view === 'week' ? 7 : 1)))
  }
  async function reschedule(event) {
    event.preventDefault()
    const dueDate = new FormData(event.currentTarget).get('dueDate')
    setBusy(true); setNotice({})
    try {
      const task = await api('/api/tasks/' + editing.id)
      if (task.projectId !== editing.projectId || task.dueDate !== editing.dueDate || task.version !== editing.version) {
        setEditing(null)
        setNotice({ error: 'The task changed. Select it again from the refreshed calendar.' })
        return
      }
      await api('/api/tasks/' + editing.id, { method: 'PUT', body: { ...task, dueDate } })
      setEditing(null)
      setNotice({ success: 'Due date updated.' })
    } catch (error) {
      if (error.status === 409) setEditing(null)
      setNotice({ error: error.status === 409 ? 'The task changed. Select it again from the refreshed calendar.' : error.message })
    }
    finally { refresh(value => value + 1); setBusy(false) }
  }
  return <><div className="page-heading"><p className="eyebrow">Planning · UTC dates</p><h1>Calendar</h1>
    <p className="muted">Task due dates in projects you can access.</p></div>
    <div className="panel filters actions">
      <label>View<select value={view} onChange={event => setView(event.target.value)}><option value="month">Month</option><option value="week">Week</option><option value="day">Day</option></select></label>
      {[['Project', 'projectId', projects.data],
        ['Status', 'status', ['To Do', 'In Progress', 'Done'].map(name => ({ id: name, name }))]].map(([label, key, options]) =>
        <label key={key}>{label}<select value={filters[key] || ''} onChange={event => setFilters({ ...filters, [key]: event.target.value })}>
          <option value="">All</option>{options?.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>)}
      <label>Assignee ID<input type="number" min="1" value={filters.assigneeId || ''} onChange={event => {
        if (/^\d*$/.test(event.target.value)) setFilters({ ...filters, assigneeId: event.target.value })
      }} /></label>
      <button className="secondary" onClick={() => shift(-1)}>Previous</button>
      <button className="secondary" onClick={() => setAnchor(new Date(today))}>Today</button>
      <button className="secondary" onClick={() => shift(1)}>Next</button>
    </div>
    <h2>{view === 'month' ? anchor.toLocaleDateString(undefined, { month: 'long', year: 'numeric', timeZone: 'UTC' }) : dateKey(days[0]) + ' – ' + dateKey(days.at(-1))}</h2>
    {tasks.loading && <State loading>Loading calendar…</State>}
    {projects.error && <p role="alert">Could not load the project filter.</p>}
    {tasks.error && <p role="alert">{tasks.error}</p>}
    {notice.error && <p role="alert">{notice.error}</p>}
    {notice.success && <p role="status">{notice.success}</p>}
    {editing && <section className="panel"><h3>Reschedule {editing.title}</h3>
      {options.loading && <State loading>Checking task permissions…</State>}
      {options.error && <p role="alert">{options.error}</p>}
      {options.data && !options.data.canWrite && <State>You have read-only access to this project.</State>}
      {options.data?.canWrite && <form onSubmit={reschedule} className="actions">
        <label>New due date (UTC)<input type="date" name="dueDate" min={today} required defaultValue={editing.dueDate} /></label>
        <button disabled={busy}>{busy ? 'Saving…' : 'Save due date'}</button>
      </form>}
      <button className="secondary" disabled={busy} onClick={() => setEditing(null)}>Close</button>
    </section>}
    {tasks.data?.length === 0 && <State>No dated tasks in this view.</State>}
    {tasks.data && <div className={'calendar-grid' + (view === 'day' ? ' calendar-day' : '')}>
      {days.map(day => { const key = dateKey(day); return <section className="panel" key={key} aria-label={key}>
        <strong>{key}{key === today && ' · Today'}</strong>
        <ul className="report-list">{tasks.data.filter(task => task.dueDate === key).map(task => <li key={task.id}>
          <Link to={taskUrl(task.projectId, task.id)}>{task.title}</Link>
          <button type="button" className="secondary" disabled={busy} onClick={() => { setEditing(task); setNotice({}) }}>Reschedule</button>
          <span className={key < today && task.status !== 'Done' ? 'badge overdue' : 'badge count'}>{task.priority}{key < today && task.status !== 'Done' ? ' · Overdue' : ''}</span></li>)}</ul>
      </section> })}
    </div>}
    {tasks.data && <section className="panel upcoming-panel"><h2>Upcoming deadlines in this view</h2>
      {upcoming.length ? <ul className="report-list">{upcoming.map(task => <li key={task.id}><Link to={taskUrl(task.projectId, task.id)}>{task.title}</Link><time>{task.dueDate}</time></li>)}</ul> : <State>No upcoming deadlines in this view.</State>}
    </section>}
  </>
}
