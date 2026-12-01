import React, { useContext, useEffect, useMemo, useState } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter, Link, Navigate, Route, Routes, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { createUserWithEmailAndPassword, onAuthStateChanged, sendEmailVerification, sendPasswordResetEmail, signInWithEmailAndPassword, signOut, updateProfile } from 'firebase/auth'
import { auth, configured } from './firebase'
import { createApi } from './api'
import Board from './Board'
import Workspaces from './Workspaces'
import Landing from './Landing'
import AppShell, { Appearance } from './AppShell'
import MyTasks from './MyTasks'
import Notifications, { communicationEnabled } from './Notifications.jsx'
import Assistant from './Assistant.jsx'
import { Calendar, GlobalSearch } from './Productivity.jsx'
import Reports from './Reports.jsx'
import Help from './Help.jsx'
import { AcceptInvitation, invitationsEnabled } from './Invitations'
import { useResource } from './useResource'
import { Icon, State } from './ui'
import './style.css'

function Credentials({ signup = false, reset = false, invite = false }) {
  const navigate = useNavigate()
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [visible, setVisible] = useState(false)
  const [notice, setNotice] = useState('')
  async function submit(event) {
    event.preventDefault()
    const values = new FormData(event.currentTarget)
    setBusy(true); setError('')
    try {
      if (reset) {
        await sendPasswordResetEmail(auth, values.get('email'))
        setNotice('If an account exists for this address, check its inbox for a reset link.')
        return
      }
      await (signup ? createUserWithEmailAndPassword : signInWithEmailAndPassword)(
        auth, values.get('email'), values.get('password'))
      if (!invite) navigate(signup ? '/welcome' : '/overview', { replace: true })
    } catch (cause) {
      if (reset && cause.code === 'auth/user-not-found')
        setNotice('If an account exists for this address, check its inbox for a reset link.')
      else setError(cause.code === 'auth/invalid-credential' ? 'Email or password is incorrect.' :
        reset ? 'Could not send the reset link. Try again later.' : cause.message)
    } finally { setBusy(false) }
  }
  return <section className="panel auth"><span className="symbol"><Icon name="board" /></span>
    <p className="eyebrow">Your workspace</p><h1>{reset ? 'Reset your password' : signup ? 'Create your account' : 'Welcome back'}</h1>
    <p className="muted">{reset ? 'Enter your email to request a password reset link.' : signup ? 'Start organizing projects and tracking tasks in one place.' : 'Sign in to pick up where you left off.'}</p>
    <form onSubmit={submit}>
      <label>Email address<input name="email" type="email" autoComplete="email" placeholder="you@example.com" required /></label>
      {!reset && <><label>Password<input name="password" type={visible ? 'text' : 'password'} minLength={signup ? 6 : undefined}
        autoComplete={signup ? 'new-password' : 'current-password'} required /></label>
        <button type="button" className="secondary" aria-pressed={visible} onClick={() => setVisible(!visible)}>{visible ? 'Hide password' : 'Show password'}</button></>}
      {error && <p role="alert">{error}</p>}
      {notice && <p role="status">{notice}</p>}
      <button disabled={busy}>{busy ? 'Please wait…' : reset ? 'Send reset link' : signup ? 'Sign up' : 'Log in'}</button>
    </form>
    <div className="actions"><Link to={invite ? '/invite' + (signup ? '' : '?signup=1') + location.hash : signup || reset ? '/login' : '/signup'}>{signup || reset ? 'Back to sign in' : 'Create an account'}</Link>
      {!signup && !reset && <Link to="/forgot-password">Forgot password?</Link>}</div>
  </section>
}

function InviteCredentials() {
  const [params] = useSearchParams()
  const signup = params.has('signup')
  return <Credentials key={String(signup)} signup={signup} invite />
}

function Projects({ api }) {
  const [params, setParams] = useSearchParams()
  const [listView, setListView] = useState(false)
  const [revision, refresh] = useState(0)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const projects = useResource(api, '/api/projects', revision)
  const report = useResource(api, '/api/reports/overdue-by-user', revision)
  const search = params.get('q') || ''
  const visible = projects.data?.filter(project => project.name.toLowerCase().includes(search.toLowerCase()))
  async function create(event) {
    event.preventDefault()
    const form = event.currentTarget
    const values = Object.fromEntries(new FormData(form))
    if (!values.name.trim()) { setError('Enter a project name.'); return }
    setBusy(true); setError('')
    try { await api('/api/projects', { method: 'POST', body: values }); form.reset(); refresh(value => value + 1) }
    catch (cause) { setError(cause.message) }
    finally { setBusy(false) }
  }
  return <>
    <div className="page-heading"><p className="eyebrow">Workspace overview</p><h1>Your projects</h1>
      <p className="muted">Open a board, start a project, or see what needs attention.</p></div>
    <div className="dashboard">
      <section className="project-list" aria-labelledby="project-list-title">
        <div className="section-heading"><h2 id="project-list-title">Project boards</h2>
          {projects.data && <span className="count">{projects.data.length}</span>}</div>
        {projects.loading && <State loading>Loading projects…</State>}
        {projects.error && <p role="alert">{projects.error} <button className="secondary" onClick={() => refresh(value => value + 1)}>Retry</button></p>}
        {projects.data?.length === 0 && <State>No projects yet. Create a project to get started.</State>}
        <div className="actions project-toolbar"><label>Filter by name<input type="search" value={search} onChange={event => setParams(event.target.value ? { q: event.target.value } : {}, { replace: true })} /></label>
          <button className="secondary" aria-pressed={listView} onClick={() => setListView(!listView)}>{listView ? 'Grid view' : 'List view'}</button></div>
        {projects.data?.length > 0 && visible?.length === 0 && <State>No projects match your search.</State>}
        {visible?.length > 0 && <ul className={'tiles' + (listView ? ' list-view' : '')}>{visible.map(project => <li className="panel project-card" key={project.id}>
          <span className="symbol"><Icon name="folder" /></span>
          <h3><Link to={'/projects/' + project.id}>{project.name}</Link></h3>
          <p>{project.description || 'No description yet.'}</p>
          <Link className="card-link" to={'/projects/' + project.id} aria-label={'Open board: ' + project.name}>Open board <Icon name="arrow" /></Link>
        </li>)}</ul>}
      </section>
      <aside className="dashboard-side" aria-label="Project tools">
    <form className="panel create-project" onSubmit={create}>
      <div className="section-heading"><span className="symbol"><Icon name="plus" /></span><h2>New project</h2></div>
      <label>Name<input key={params.get('create') || 'default'} autoFocus={params.has('create')} name="name" required maxLength={150} /></label>
      <label>Description<textarea name="description" maxLength={4000} /></label>
      {error && <p role="alert">{error}</p>}
      <button disabled={busy}><Icon name="plus" />{busy ? 'Creating…' : 'Create project'}</button>
    </form>
    <section className="panel report"><div className="section-heading"><span className="symbol warning"><Icon name="clock" /></span><h2>Overdue tasks</h2></div>
      <p className="muted">Unfinished tasks past their due date, grouped by assignee.</p>
      {report.loading && <State loading>Loading report…</State>}
      {report.error && <p role="alert">{report.error}</p>}
      {report.data?.length === 0 && <State>No assigned overdue tasks.</State>}
      {report.data?.length > 0 && <ul className="report-list">{report.data.map(row => <li key={row.userId}>
        <span>{row.name}</span><span className="badge overdue">{row.count} overdue</span>
      </li>)}</ul>}
    </section>
      </aside>
    </div>
  </>
}

function ProjectBoard(props) {
  const { id, workspaceId } = useParams()
  return <Board key={(workspaceId || 'personal') + ':' + id} id={id} workspaceId={workspaceId} {...props} />
}

function WorkspaceRoute({ api }) {
  const { id, section } = useParams()
  return <Workspaces api={api} id={id} section={section} />
}

function Overview({ api, user }) {
  const projects = useResource(api, '/api/projects')
  const report = useResource(api, '/api/reports/overdue-by-user')
  const assignedOverdue = report.data?.reduce((total, row) => total + row.count, 0)
  return <><div className="page-heading"><p className="eyebrow">Personal overview</p>
    <h1>{user.displayName ? 'Welcome, ' + user.displayName : 'Welcome to TeamFlow'}</h1>
    <p className="muted">Your personal projects and daily priorities.</p></div>
    <div className="marketing-grid">
      <section className="panel"><h2>Projects you own</h2>{projects.loading ? <State loading>Loading projects…</State> : projects.error ? <p role="alert">{projects.error}</p> : <strong className="metric">{projects.data.length}</strong>}</section>
      <section className="panel"><h2>Assigned overdue tasks</h2>{report.loading ? <State loading>Loading report…</State> : report.error ? <p role="alert">{report.error}</p> : <strong className="metric">{assignedOverdue}</strong>}</section>
      <section className="panel"><h2>Quick actions</h2><div className="actions"><Link to="/projects?create=1">Create a project</Link><Link to="/workspaces?create=1">Create a workspace</Link></div></section>
    </div>
    <section className="panel"><h2>Recent personal projects</h2>
      {projects.loading && <State loading>Loading projects…</State>}
      {projects.error && <p role="alert">{projects.error}</p>}
      {projects.data?.length === 0 && <State>No personal projects yet.</State>}
      {projects.data?.length > 0 && <ul className="report-list">{projects.data.slice(0, 5).map(project =>
        <li key={project.id}><Link to={'/projects/' + project.id}>{project.name}</Link></li>)}</ul>}
    </section>
  </>
}

function Profile({ user, api, onProfileSaved, welcome = false }) {
  const appearance = useContext(Appearance)
  const [name, setName] = useState(user.displayName || '')
  const workspaces = useResource(api, '/api/workspaces')
  async function accountAction(action, success) {
    setBusy(true); setNotice({})
    try { await action(); setNotice({ success }) }
    catch { setNotice({ error: 'Could not update your account. Try again.' }) }
    finally { setBusy(false) }
  }
  const [verified, setVerified] = useState(user.emailVerified)
  const [busy, setBusy] = useState(false)
  const [notice, setNotice] = useState({})
  async function verify(refresh) {
    setBusy(true); setNotice({})
    try {
      if (refresh) { await user.reload(); setVerified(user.emailVerified) }
      else { await sendEmailVerification(user); setNotice({ success: 'Verification email sent. Check your inbox.' }) }
    } catch { setNotice({ error: 'Could not complete verification. Try again later.' }) }
    finally { setBusy(false) }
  }
  return <section className="panel profile-panel"><p className="eyebrow">Account</p><h1>{welcome ? 'Welcome to TeamFlow' : 'Profile settings'}</h1>
    {!welcome && <form onSubmit={event => {
      event.preventDefault()
      accountAction(async () => {
        await updateProfile(user, { displayName: name.trim() || null })
        setName(user.displayName || '')
        onProfileSaved()
      }, 'Profile saved.')
    }}>
      <h2>Personal information</h2>
      <label>Full name<input autoComplete="name" maxLength={100} value={name} onChange={event => setName(event.target.value)} /></label>
      <label>Email address<input value={user.email || ''} readOnly /></label>
      <div className="actions"><button disabled={busy}>Save changes</button>
        <button type="button" className="secondary" disabled={busy} onClick={() => setName(user.displayName || '')}>Reset changes</button></div>
    </form>}
    <h2>Account security</h2><p className="muted">{verified ? 'Email verified' : 'Email not verified yet'}</p>
    {notice.error && <p role="alert">{notice.error}</p>}{notice.success && <p role="status">{notice.success}</p>}
    {!verified && <div className="actions"><button disabled={busy} onClick={() => verify(false)}>Send verification email</button><button className="secondary" disabled={busy} onClick={() => verify(true)}>Check verification</button></div>}
    {!welcome && <>
      <dl>{user.metadata.creationTime && <><dt>Account created</dt><dd>{new Date(user.metadata.creationTime).toLocaleDateString()}</dd></>}
        {user.metadata.lastSignInTime && <><dt>Last sign-in</dt><dd>{new Date(user.metadata.lastSignInTime).toLocaleString()}</dd></>}</dl>
      <div className="actions">{user.email && <button className="secondary" disabled={busy} onClick={() =>
        accountAction(() => sendPasswordResetEmail(auth, user.email), 'Password reset email sent.')}>Send password reset email</button>}
        <button className="secondary" disabled={busy} onClick={() => accountAction(() => signOut(auth), 'Signed out.')}>Sign out</button></div>
      {appearance && <><h2>Appearance</h2><label>Theme<select value={appearance.theme} onChange={event => appearance.changeTheme(event.target.value)}>
        <option value="light">Light</option><option value="dark">Dark</option><option value="system">System</option>
      </select></label></>}
      <h2>My workspaces</h2>
      {workspaces.loading && <State loading>Loading workspaces�</State>}
      {workspaces.error && <p role="alert">{workspaces.error}</p>}
      {workspaces.data?.length === 0 && <State>No active workspaces.</State>}
      {workspaces.data?.length > 0 && <ul className="report-list">{workspaces.data.map(workspace =>
        <li key={workspace.id}><Link to={'/workspaces/' + workspace.id}>{workspace.name}</Link><span>{workspace.role}</span></li>)}</ul>}
    </>}
    {welcome && <Link to="/workspaces?create=1">Create your first workspace</Link>}
  </section>
}


function App() {
  const [session, setSession] = useState({ loading: true })
  const [error, setError] = useState('')
  useEffect(() => configured ? onAuthStateChanged(auth, user => setSession({ user })) : undefined, [])
  const user = session.user
  const api = useMemo(() => user && createApi(user), [user])
  function requireUser(page) {
    if (!configured) return <main><p role="alert">Configure Firebase using frontend/.env.example to use the application.</p></main>
    if (session.loading) return <main><State loading>Checking session…</State></main>
    if (!user) return <Navigate to="/login" replace />
    return <AppShell key={user.uid} api={api} userId={user.uid} accountName={user.displayName || user.email} logout={() => { setError(''); signOut(auth).catch(cause => setError(cause.message)) }}>
      {error && <p role="alert">{error}</p>}{page}
    </AppShell>
  }
  function authPage(page) {
    if (user) return <Navigate to="/overview" replace />
    return <main className="auth-page"><div className="auth-layout">
      <div className="auth-brand"><Link to="/" className="brand"><span className="brand-symbol"><Icon name="board" /></span>TeamFlow</Link>
        <h2>A clear view of every project.</h2><p>Plan your next steps, track progress, and keep work organized.</p></div>
      {configured ? page : <p role="alert">Firebase is not configured. Fill in frontend/.env.local from the template.</p>}
    </div></main>
  }
  return <Routes>
    <Route path="/" element={<Landing signedIn={Boolean(user)} />} />
    <Route path="/login" element={authPage(<Credentials key="login" />)} />
    <Route path="/signup" element={authPage(<Credentials key="signup" signup />)} />
    <Route path="/forgot-password" element={authPage(<Credentials key="reset" reset />)} />
    <Route path="/overview" element={requireUser(<Overview api={api} user={user} />)} />
    {invitationsEnabled && <Route path="/invite" element={user ? requireUser(<AcceptInvitation api={api} user={user} />) :
      session.loading && configured ? <main><State loading>Checking session…</State></main> :
        authPage(<InviteCredentials />)} />}
    <Route path="/reports" element={requireUser(<Reports api={api} />)} />
    <Route path="/help" element={requireUser(<Help />)} />
    <Route path="/my-tasks" element={requireUser(<MyTasks api={api} />)} />
    {communicationEnabled && <Route path="/notifications" element={requireUser(<Notifications api={api} />)} />}
    <Route path="/assistant" element={requireUser(<Assistant api={api} />)} />
    <Route path="/upcoming/ai" element={<Navigate to="/assistant" replace />} />
    <Route path="/calendar" element={requireUser(<Calendar api={api} />)} />
    <Route path="/search" element={requireUser(<GlobalSearch api={api} />)} />
    <Route path="/upcoming/calendar" element={<Navigate to="/calendar" replace />} />
    <Route path="/upcoming/my-tasks" element={<Navigate to="/my-tasks" replace />} />
    <Route path="/profile" element={requireUser(<Profile user={user} api={api} onProfileSaved={() => setSession({ user })} />)} />
    <Route path="/welcome" element={requireUser(<Profile user={user} api={api} welcome />)} />
    <Route path="/projects" element={requireUser(<Projects api={api} />)} />
    <Route path="/projects/:id" element={requireUser(<ProjectBoard api={api} user={user} />)} />
    <Route path="/workspaces/:workspaceId/projects/:id" element={requireUser(<ProjectBoard api={api} user={user} />)} />
    <Route path="/workspaces/:id?/:section?" element={requireUser(<WorkspaceRoute api={api} />)} />
    <Route path="*" element={<Navigate to="/" replace />} />
  </Routes>
}

createRoot(document.getElementById('root')).render(<BrowserRouter><App /></BrowserRouter>)
