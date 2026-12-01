import React, { useEffect, useRef, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { useResource } from './useResource'
import { Invitations, invitationsEnabled } from './Invitations'
import ProjectProgress from './ProjectProgress.jsx'
import Reports from './Reports.jsx'
import { Icon, State } from './ui'
import { Calendar } from './Productivity.jsx'
import { projectPath } from './workspaceRoutes.js'

function WorkspaceForm({ save, initial, label, close, autoFocus = false }) {
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState({})
  async function submit(event) {
    event.preventDefault()
    const form = event.currentTarget
    const body = Object.fromEntries(new FormData(form))
    if (!body.name.trim()) { setMessage({ error: 'Enter a name.' }); return }
    setBusy(true)
    setMessage({})
    try {
      await save(body)
      if (!initial) form.reset()
      setMessage({ success: 'Saved successfully.' })
    } catch (error) { setMessage({ error: error.message }) }
    finally { setBusy(false) }
  }
  return <form onSubmit={submit}>
    <label>Name<input name="name" required maxLength={150} defaultValue={initial?.name} autoFocus={autoFocus} /></label>
    <label>Description<textarea name="description" maxLength={4000} defaultValue={initial?.description ?? ''} /></label>
    {message.error && <p role="alert">{message.error}</p>}
    {message.success && <p role="status">{message.success}</p>}
    <div className="actions"><button disabled={busy}>{busy ? 'Saving…' : label}</button>
      {close && <button className="secondary" type="button" onClick={close}>Cancel</button>}</div>
  </form>
}

function CreateWorkspace({ save, close }) {
  const dialog = useRef(null)
  useEffect(() => { dialog.current.showModal() }, [])
  return <dialog ref={dialog} className="panel workspace-dialog" aria-labelledby="create-workspace-title" onClose={close}>
    <h2 id="create-workspace-title">New workspace</h2>
    <p className="muted">Organize your projects in a dedicated workspace.</p>
    <WorkspaceForm label="Create workspace" save={save} close={close} />
  </dialog>
}

function WorkspaceOverview({ api, id }) {
  const result = useResource(api, '/api/workspaces/' + id + '/overview')
  if (result.loading) return <State loading>Loading workspace metrics…</State>
  if (result.error) return <p role="alert">{result.error}</p>
  const { totals, deadlines, projectCount, memberCount } = result.data
  const metrics = [['Projects', projectCount], ['Members', memberCount],
    ['Tasks', totals.reduce((sum, row) => sum + row.count, 0)],
    ...['To Do', 'In Progress', 'Done'].map(status => [status, totals.find(row => row.status === status)?.count ?? 0]),
    ['Overdue', totals.reduce((sum, row) => sum + row.overdue, 0)]]
  return <><div className="marketing-grid">{metrics.map(([name, value]) =>
    <section className="panel" key={name}><h2>{name}</h2><strong className="metric">{value}</strong></section>)}</div>
    <section className="panel"><h2>Upcoming deadlines</h2>
      {deadlines.length ? <ul className="report-list">{deadlines.map(item => <li key={item.id}>
        <Link to={projectPath(item.projectId, id, '?task=' + item.id)}>{item.title}</Link><time>{item.dueDate}</time>
      </li>)}</ul> : <State>No upcoming deadlines.</State>}</section></>
}

function WorkspaceContent({ api, id, section, refresh }) {
  const base = '/api/workspaces/' + id
  const [updatedWorkspace, setUpdatedWorkspace] = useState(null)
  const summary = useResource(api, base)
  const workspace = updatedWorkspace ?? summary.data
  const canWrite = ['Owner', 'Admin'].includes(workspace?.role)
  if (summary.loading) return <State loading>Loading workspace…</State>
  if (summary.error) return <p role="alert">{summary.error}</p>
  return <>
    <div className="page-heading"><p className="eyebrow">Workspace · {workspace.role}</p>
      <h1>{workspace.name}</h1>{workspace.description && <p className="muted">{workspace.description}</p>}</div>
    {!section && <WorkspaceOverview api={api} id={id} />}
    {section === 'calendar' ? <Calendar api={api} workspaceId={id} /> :
    section === 'reports' ? <Reports key={id} api={api} workspaceId={id} /> :
    section === 'settings' ? <section className="panel workspace-editor"><h2>Workspace settings</h2>
      {canWrite ? <WorkspaceForm initial={workspace} label="Save settings" save={async body => {
        const updated = await api(base, { method: 'PUT', body })
        setUpdatedWorkspace(updated)
        refresh()
      }} /> : <p className="muted">Only owners and admins can change settings.</p>}
    </section> : <WorkspaceListing key={section || 'projects'} api={api} base={base}
      members={section === 'members'} canWrite={canWrite} role={workspace.role} workspace={workspace} />}
    {section === 'members' && canWrite && invitationsEnabled && <Invitations api={api} id={id} role={workspace.role} />}
    {section === 'projects' &&
      <ProjectProgress api={api} path={base + '/progress'} />}
  </>
}

function WorkspaceListing({ api, base, members, canWrite, role, workspace }) {
  const [params] = useSearchParams()
  const [revision, refresh] = useState(0)
  const [notice, setNotice] = useState({})
  const [busy, setBusy] = useState(false)
  const [search, setSearch] = useState('')
  const [listView, setListView] = useState(false)
  const path = base + (members ? '/members' : '/projects')
  const result = useResource(api, path, revision)
  const items = result.data?.filter(item => members || item.name.toLowerCase().includes(search.toLowerCase()))
  async function changeMember(item, nextRole) {
    if (!window.confirm(nextRole ? 'Change this member’s role?' : 'Remove this member’s workspace access?')) return
    setBusy(true); setNotice({})
    try {
      await api(path + '/' + item.userId, { method: nextRole ? 'PUT' : 'DELETE', body: nextRole ? { role: nextRole } : undefined })
      setNotice({ success: nextRole ? 'Role updated.' : 'Member removed.' })
      refresh(value => value + 1)
    } catch (error) { setNotice({ error: error.message }) }
    finally { setBusy(false) }
  }
  return <section>
    <h2 className="section-heading">{members ? 'Workspace members' : 'Project boards'}</h2>
    {result.loading && <State loading>Loading {members ? 'members' : 'projects'}…</State>}
    {result.error && <p role="alert">{result.error}</p>}
    {notice.error && <p role="alert">{notice.error}</p>}
    {notice.success && <p role="status">{notice.success}</p>}
    {result.data?.length === 0 && <State>{members ? 'No active members.' : 'No projects in this workspace yet.'}</State>}
    {!members && <div className="actions project-toolbar"><label>Search projects<input type="search" value={search}
      onChange={event => setSearch(event.target.value)} /></label>
      <button className="secondary" onClick={() => setListView(value => !value)}>{listView ? 'Grid view' : 'List view'}</button></div>}
    {result.data?.length > 0 && !items.length && <State>No matching projects.</State>}
    {items?.length > 0 && <ul className={'tiles' + (listView ? ' list-view' : '')}>{items.map(item => members ?
      <li className="panel project-card" key={item.userId}><Icon name="user" /><h3>{item.name}</h3><span className="badge count">{item.role}</span>
        {import.meta.env.VITE_MEMBER_MANAGEMENT_ENABLED === 'true' && canWrite &&
          item.role !== 'Owner' && (role === 'Owner' || item.role !== 'Admin') &&
          <div className="actions"><label>Change role<select disabled={busy} value={item.role}
            onChange={event => changeMember(item, event.target.value)}>
            {['Member', 'Viewer', ...(role === 'Owner' ? ['Admin'] : [])].map(option => <option key={option}>{option}</option>)}
          </select></label><button className="secondary" disabled={busy} onClick={() => changeMember(item)}>Remove</button></div>}
      </li> :
      <li className="panel project-card" key={item.id}><span className="symbol"><Icon name="folder" /></span>
        <h3><Link to={projectPath(item.id, workspace.id)}>{item.name}</Link></h3><p>{item.description || 'No description yet.'}</p></li>)}</ul>}
    {!members && canWrite && <div className="panel workspace-editor"><h2>New project in {workspace.name}</h2>
      <WorkspaceForm key={params.has('create') ? 'quick-create' : 'default'} autoFocus={params.has('create')} label="Create project" save={async body => {
        await api(path, { method: 'POST', body })
        refresh(value => value + 1)
      }} />
    </div>}
  </section>
}

export default function Workspaces({ api, id, section }) {
  const navigate = useNavigate()
  const [revision, refresh] = useState(0)
  const [params, setParams] = useSearchParams()
  const creating = params.has('create')
  const setCreating = open => setParams(open ? { create: '1' } : {}, { replace: true })
  const list = useResource(api, '/api/workspaces', revision)
  return <div>
    <div className="workspace-content">
      {id ? <WorkspaceContent key={id} api={api} id={id} section={section} refresh={() => refresh(value => value + 1)} /> :
        <><div className="page-heading"><p className="eyebrow">Workspace overview</p><h1>Your workspaces</h1></div>
          {list.loading && <State loading>Loading workspaces…</State>}{list.error && <p role="alert">{list.error}</p>}
          <button onClick={() => setCreating(true)}><Icon name="plus" />New workspace</button>
          {list.data?.length === 0 && <State>Create a workspace to start organizing projects.</State>}
          {list.data?.length > 0 && <ul className="tiles">{list.data.map(item => <li className="panel project-card" key={item.id}>
            <span className="symbol"><Icon name="board" /></span><h3><Link to={'/workspaces/' + item.id}>{item.name}</Link></h3>
            <p>{item.description || 'No description yet.'}</p><span className="badge count">{item.role}</span>
          </li>)}</ul>}</>}
    </div>
    {creating && <CreateWorkspace close={() => setCreating(false)} save={async body => {
      const workspace = await api('/api/workspaces', { method: 'POST', body })
      setCreating(false)
      refresh(value => value + 1)
      navigate('/workspaces/' + workspace.id)
    }} />}
  </div>
}
