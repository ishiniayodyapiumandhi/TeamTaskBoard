import React, { useRef, useState } from 'react'
import { Link, Navigate, useSearchParams } from 'react-router-dom'
import { useResource } from './useResource'
import { priorities, statuses, taskPayload } from './tasks'
import TaskDiscussion from './TaskDiscussion.jsx'
import { Icon, State } from './ui'
import { projectPath, workspacePath } from './workspaceRoutes.js'

const columnStyles = { 'To Do': 'todo', 'In Progress': 'progress', Done: 'done' }
const emptyFilters = { priority: '', search: '' }

function TaskMeta({ task, members = [] }) {
  const overdue = task.status !== 'Done' && task.dueDate && task.dueDate < new Date().toISOString().slice(0, 10)
  return <div className="task-meta">
    <span className={'badge priority-' + task.priority.toLowerCase()}>{task.priority} priority</span>
    <span className={overdue ? 'badge overdue' : 'meta-item'}><Icon name="clock" />
      {task.dueDate ? <>{overdue ? 'Overdue · ' : 'Due '}<time dateTime={task.dueDate}>{task.dueDate}</time></> : 'No due date'}
    </span>
    <span className="meta-item"><Icon name="user" />{task.assigneeId ? members?.find(member => member.id === task.assigneeId)?.name || 'Assignee #' + task.assigneeId : 'Unassigned'}</span>
  </div>
}

function Column({ api, id, status, filters, revision, edit, view, options, add, drag, drop }) {
  const [page, setPage] = useState(1)
  const query = new URLSearchParams({ ...filters, status, page, pageSize: 10 })
  const { data, loading, error } = useResource(api, '/api/projects/' + id + '/tasks?' + query, revision)
  return <section className={'column ' + columnStyles[status]}
    onDragOver={event => { if (options?.canWrite && event.dataTransfer.types.includes('application/x-teamflow-task')) event.preventDefault() }}
    onDrop={event => { if (options?.canWrite && event.dataTransfer.types.includes('application/x-teamflow-task')) { event.preventDefault(); drop(status) } }}>
    <div className="section-heading column-heading"><span className="status-dot" /><h2>{status}</h2>
      {data && <span className="count" aria-label={data.totalCount + ' tasks'}>{data.totalCount}</span>}
      {options?.canWrite && <button className="secondary" onClick={() => add(status)} aria-label={'Add task to ' + status}><Icon name="plus" /></button>}</div>
    {loading && <State loading>Loading tasks…</State>}
    {error && <p role="alert">{error}</p>}
      {reload && <button type="button" className="secondary" disabled={busy} onClick={reload}>Reload task and discard edits</button>}
    {data?.items.length === 0 && <State>No tasks on this page.</State>}
    {data?.items.map(task => <article className="panel task-card" key={task.id} draggable={Boolean(options?.canWrite)}
      onDragStart={event => { event.dataTransfer.setData('application/x-teamflow-task', String(task.id)); drag(task) }}
      onDragEnd={() => drag(null)}>
      <h3>{task.title}</h3><TaskMeta task={task} members={options?.members} />
      <div className="actions card-actions"><button className="secondary" onClick={() => view({ ...task })}><Icon name="chat" />Details</button>
        {options?.canWrite && <button className="secondary" onClick={() => edit({ ...task })}>Edit / move</button>}</div>
    </article>)}
    {(page > 1 || data?.totalCount > 10) && <div className="actions pagination">
      <button className="secondary" disabled={loading || page === 1} onClick={() => setPage(page - 1)}>Previous</button>
      <span>Page {page}</span>
      <button className="secondary" disabled={!data || page * 10 >= data.totalCount} onClick={() => setPage(page + 1)}>Next</button>
    </div>}
  </section>
}

function TaskForm({ task, save, remove, close, busy, error, options, projectName, reload }) {
  return <section className="panel editor">
    <p className="eyebrow">Task settings</p>
    <h2>{task.id ? 'Edit or move task' : 'Create task'}</h2>
    <p className="muted">Project: {projectName}</p>
    <form onSubmit={event => { event.preventDefault(); save(Object.fromEntries(new FormData(event.currentTarget))) }}>
      <label>Title<input name="title" defaultValue={task.title} required maxLength={200} /></label>
      <label>Description<textarea name="description" defaultValue={task.description ?? ''} maxLength={4000} /></label>
      <div className="form-grid">
        <label>Status<select name="status" defaultValue={task.status}>{statuses.map(item => <option key={item}>{item}</option>)}</select></label>
        <label>Priority<select name="priority" defaultValue={task.priority}>{priorities.map(item => <option key={item}>{item}</option>)}</select></label>
        <label>Due date (UTC)<input name="dueDate" type="date" defaultValue={task.dueDate ?? ''} /></label>
        <label>Assignee<select name="assigneeId" defaultValue={task.assigneeId ?? ''}>
          <option value="">Unassigned</option>
          {task.assigneeId && !options.members.some(member => member.id === task.assigneeId) &&
            <option value={task.assigneeId}>Keep previous assignee</option>}
          {options.members.map(member => <option key={member.id} value={member.id}>{member.name}</option>)}
        </select></label>
      </div>
      <p className="field-help">Choose an eligible assignee or leave the task unassigned.</p>
      {error && <p role="alert">{error}</p>}
      {reload && <button type="button" className="secondary" disabled={busy} onClick={reload}>Reload task and discard edits</button>}
      <div className="actions"><button disabled={busy}>{busy ? 'Saving…' : task.id ? 'Save task' : 'Create task'}</button>
        <button className="secondary" type="button" disabled={busy} onClick={close}>Cancel</button>
        {task.id && options?.canDelete && <button className="danger" type="button" disabled={busy} onClick={remove}>Delete task</button>}</div>
    </form>
  </section>
}

export default function Board({ api, id, user, workspaceId }) {
  const [filters, setFilters] = useState(emptyFilters)
  const [filterDraft, setFilterDraft] = useState(emptyFilters)
  const submitting = useRef(false)
  const [listView, setListView] = useState(false)
  const [revision, refresh] = useState(0)
  const [editing, edit] = useState(null)
  const [selected, view] = useState(null)
  const [busy, setBusy] = useState(false)
  const [conflict, setConflict] = useState(false)
  const [error, setError] = useState('')
  const [moveNotice, setMoveNotice] = useState({})
  const [saveNotice, setSaveNotice] = useState('')
  const [dragged, setDragged] = useState(null)
  const project = useResource(api, '/api/projects/' + id)
  const [params, setParams] = useSearchParams()
  const linkedId = params.get('task')
  const linked = useResource(api, linkedId && /^\d+$/.test(linkedId) ? '/api/tasks/' + linkedId : null)
  const detail = selected ?? (linked.data?.projectId === Number(id) ? linked.data : null)
  const assignment = useResource(api, '/api/projects/' + id + '/assignment-options', revision)
  const actualWorkspace = project.data?.workspaceId
  const workspace = useResource(api, actualWorkspace ? '/api/workspaces/' + actualWorkspace : null)
  function clearDetails() { view(null); if (linkedId) setParams({}, { replace: true }) }
  function open(task) { setConflict(false); setError(''); setSaveNotice(''); clearDetails(); edit(task) }
  async function move(status) {
    const task = dragged
    setDragged(null)
    if (submitting.current || !task || task.status === status || !assignment.data?.canWrite) return
    submitting.current = true
    setBusy(true); setMoveNotice({})
    try {
      await api('/api/tasks/' + task.id, { method: 'PUT', body: { ...task, status } })
      clearDetails()
      setMoveNotice({ success: 'Task moved to ' + status + '.' })
    } catch (cause) { setMoveNotice({ error: cause.message }) }
    finally { submitting.current = false; refresh(value => value + 1); setBusy(false) }
  }
  async function mutate(method, form) {
    if (submitting.current || !editing || !assignment.data?.canWrite) return
    submitting.current = true
    setBusy(true); setError(''); setSaveNotice('')
    try {
      const saved = await api(editing.id ? '/api/tasks/' + editing.id : '/api/projects/' + id + '/tasks',
        { method, body: form ? { ...taskPayload(form, editing), version: editing.version } : undefined })
      if (method === 'POST') {
        setFilters(emptyFilters)
        setFilterDraft(emptyFilters)
        setSaveNotice('Task created in ' + saved.status + '.')
      }
      edit(null); view(null); refresh(value => value + 1)
    } catch (cause) { setConflict(cause.status === 409); setError(cause.message) }
    finally { submitting.current = false; setBusy(false) }
  }
  async function reloadTask() {
    setBusy(true)
    try { open(await api('/api/tasks/' + editing.id)); refresh(value => value + 1) }
    catch (cause) { setError(cause.message) }
    finally { setBusy(false) }
  }
  if (project.data && String(actualWorkspace ?? '') !== (workspaceId ?? ''))
    return <Navigate to={projectPath(id, actualWorkspace, params.size ? '?' + params : '')} replace />
  return <>
    <Link className="back-link" to={actualWorkspace ? workspacePath(actualWorkspace, 'projects') : '/projects'}><Icon name="back" />{workspace.data?.name || 'Projects'}</Link>
    {project.loading && <State loading>Loading project…</State>}
    {project.error && <p role="alert">{project.error}</p>}
    {project.data && <>
      <div className="page-heading board-heading">
        <div><p className="eyebrow">Project board</p><h1>{project.data.name}</h1>
          {project.data.description && <p className="muted">{project.data.description}</p>}</div>
        {assignment.data?.canWrite && <button type="button" disabled={busy} onClick={() => open({ status: 'To Do', priority: 'Medium' })}><Icon name="plus" />New task</button>}
      </div>
      <form className="actions panel filters" onSubmit={event => {
        event.preventDefault(); setFilters(filterDraft); refresh(value => value + 1)
      }}>
        <label className="search-field">Search by title<span className="input-icon"><Icon name="search" /><input name="search" type="search" maxLength={200} placeholder="Find a task…" value={filterDraft.search} onChange={event => setFilterDraft({ ...filterDraft, search: event.target.value })} /></span></label>
        <label>Priority<select name="priority" value={filterDraft.priority} onChange={event => setFilterDraft({ ...filterDraft, priority: event.target.value })}><option value="">All priorities</option>
          {priorities.map(item => <option key={item}>{item}</option>)}</select></label>
        <button className="secondary">Apply filters</button>
        <button type="button" className="secondary" aria-pressed={listView}
          onClick={() => setListView(value => !value)}>{listView ? 'Board view' : 'List view'}</button>
      </form>
      {assignment.error && <p role="alert">{assignment.error}</p>}
      {assignment.loading && <State loading>Checking task permissions…</State>}
      {saveNotice && <p role="status">{saveNotice}</p>}
      {assignment.data && !assignment.data.canWrite && <State>You have read-only access to this board.</State>}
      {moveNotice.error && <p role="alert">{moveNotice.error}</p>}
      {moveNotice.success && <p role="status">{moveNotice.success}</p>}
      {editing && assignment.data?.canWrite && <TaskForm key={(editing.id ?? 'new') + ':' + editing.version} reload={conflict ? reloadTask : null} task={editing} busy={busy} error={error} options={assignment.data} projectName={project.data.name}
        save={form => mutate(editing.id ? 'PUT' : 'POST', form)}
        remove={() => { if (window.confirm('Delete this task?')) mutate('DELETE') }} close={() => edit(null)} />}
      {linked.error && <p role="alert">{linked.error}</p>}
      {detail && <section className="panel editor task-details">
        <div className="section-heading details-heading"><div><p className="eyebrow">Task details · {detail.status}</p>
          <h2>{detail.title}</h2></div><button className="secondary" onClick={clearDetails}>Close details</button></div>
        <p className="description">{detail.description || 'No description.'}</p>
        <TaskMeta task={detail} members={assignment.data?.members} />
        {assignment.data?.canWrite && <button className="secondary" onClick={() => open(detail)}>Edit / move task</button>}
        <TaskDiscussion key={detail.id} api={api} taskId={detail.id} user={user} />
      </section>}
      <div className={'board' + (listView ? ' list-view' : '')}>{statuses.map(status => <Column key={status + revision} api={api} id={id}
        status={status} filters={filters} revision={revision} options={assignment.data} edit={task => { if (!busy) open(task) }}
        add={column => { if (!busy) open({ status: column, priority: 'Medium' }) }} drag={setDragged} drop={move}
        view={task => { if (!busy) { edit(null); view(task) } }} />)}</div>
    </>}
  </>
}
