import React, { createContext, useEffect, useState } from 'react'
import { Link, NavLink, useLocation, useNavigate } from 'react-router-dom'
import { useResource } from './useResource'
import { Icon } from './ui'
import { communicationEnabled, NotificationBell } from './Notifications.jsx'
import { selectedWorkspace, workspacePath } from './workspaceRoutes.js'
import { WorkspaceScope } from './workspaceContext'

export const Appearance = createContext(null)

export default function AppShell({ api, userId, accountName, logout, children }) {
  const [collapsed, setCollapsed] = useState(false)
  const themeKey = 'teamflow-theme:' + userId
  const [theme, setTheme] = useState(() => localStorage.getItem(themeKey) || localStorage.getItem('teamflow-theme') || 'system')
  const [systemDark, setSystemDark] = useState(() => matchMedia('(prefers-color-scheme: dark)').matches)
  const dark = theme === 'dark' || (theme === 'system' && systemDark)
  function changeTheme(value) {
    localStorage.setItem(themeKey, value)
    setTheme(value)
  }
  useEffect(() => {
    const preference = matchMedia('(prefers-color-scheme: dark)')
    const update = event => setSystemDark(event.matches)
    preference.addEventListener('change', update)
    return () => preference.removeEventListener('change', update)
  }, [])
  const location = useLocation()
  const navigate = useNavigate()
  const list = useResource(api, '/api/workspaces', location.key)
  const key = 'teamflow-workspace:' + userId
  const selected = selectedWorkspace(location.pathname, list.data, localStorage.getItem(key))
  const current = list.data?.find(item => String(item.id) === selected)
  const scope = selected ? workspacePath(selected) : ''
  useEffect(() => {
    if (!list.data) return
    if (selected) localStorage.setItem(key, selected)
    else if (/^\/projects(?:\/|$)/.test(location.pathname) ||
      !list.data.some(item => String(item.id) === localStorage.getItem(key))) localStorage.removeItem(key)
  }, [selected, key, list.data, location.pathname])
  useEffect(() => {
    if (selected && location.pathname === '/overview') navigate(scope, { replace: true })
  }, [selected, scope, location.pathname, navigate])
  return <div className={'app-shell' + (collapsed ? ' collapsed' : '')} data-theme={dark ? 'dark' : 'light'}>
    <aside className="shell-sidebar" id="shell-sidebar">
      <Link className="brand" to={scope || '/overview'}><span className="brand-symbol"><Icon name="board" /></span>TeamFlow</Link>
      <label>Workspace<select disabled={list.loading || Boolean(list.error)}
        value={selected || 'personal'}
        onChange={event => navigate(event.target.value === 'personal' ? '/projects' :
          event.target.value === 'create' ? '/workspaces?create=1' : workspacePath(event.target.value))}>
        <option value="personal">{list.loading ? 'Loading workspaces…' : 'Personal Projects'}</option>
        {list.data?.map(item => <option key={item.id} value={item.id}>{item.name} · {item.role}</option>)}
        <option value="create">Create workspace…</option>
      </select></label>
      <Link className="secondary-link" to="/workspaces?create=1"><Icon name="plus" />New workspace</Link>
      <nav aria-label="Sidebar">
        <p className="eyebrow">Personal</p><NavLink to="/my-tasks">My Tasks</NavLink>
        {communicationEnabled && <NavLink to="/notifications">Notifications</NavLink>}
        <p className="eyebrow">{current?.name || 'Personal Projects'}</p>
        <NavLink end to={scope || '/overview'}>Overview</NavLink><NavLink end to={scope + '/projects'}>Projects</NavLink>
        <NavLink to={scope + '/calendar'}>Calendar</NavLink><NavLink to={scope + '/reports'}>Reports</NavLink>
        {scope && <NavLink to={scope + '/members'}>Team members</NavLink>}
        <p className="eyebrow">Tools</p>
        <NavLink to="/assistant">Task assistant</NavLink>
        <p className="eyebrow">Settings</p>
        {scope && <NavLink to={scope + '/settings'}>Workspace settings</NavLink>}
        <NavLink to="/profile"><Icon name="user" />Profile settings</NavLink><NavLink to="/help"><Icon name="chat" />Help &amp; support</NavLink>
      </nav>
    </aside>
    <div className="shell-body">
      <header className="shell-topbar">
        <button type="button" className="header-icon" title="Toggle sidebar" aria-label="Toggle sidebar" aria-controls="shell-sidebar" aria-expanded={!collapsed} onClick={() => setCollapsed(value => !value)}><Icon name="menu" /></button>
        <span className="header-context">{current?.name || 'Personal Projects'}</span>
        <Link className="header-icon" aria-label="Search TeamFlow" title="Search TeamFlow" to={'/search' + (selected ? '?workspaceId=' + selected : '')}><Icon name="search" /></Link>
        <button type="button" className="header-icon" title={dark ? 'Use light theme' : 'Use dark theme'} aria-label={dark ? 'Use light theme' : 'Use dark theme'} onClick={() => changeTheme(dark ? 'light' : 'dark')}><Icon name={dark ? 'sun' : 'moon'} /></button>
        {communicationEnabled && <NotificationBell api={api} />}
        <details className="shell-menu header-menu"><summary className="header-icon" aria-label="Account menu" title="Account menu"><span className="account-initial" aria-hidden="true">{accountName?.trim().slice(0, 1).toUpperCase() || 'T'}</span></summary><div className="panel">
          <Link to="/profile" onClick={event => { event.currentTarget.closest('details').open = false }}>Profile settings</Link>
          <Link to="/help" onClick={event => { event.currentTarget.closest('details').open = false }}>Help &amp; support</Link>
          <button type="button" className="secondary" onClick={logout}>Sign out</button></div></details>
      </header>
      <main className="shell-main">
        <nav className="breadcrumbs" aria-label="Breadcrumb"><Link to={scope || '/projects'}>{current?.name || 'Personal Projects'}</Link></nav>
        <WorkspaceScope.Provider value={scope}><Appearance.Provider value={{ theme, changeTheme }}>{children}</Appearance.Provider></WorkspaceScope.Provider>
      </main>
    </div>
  </div>
}
