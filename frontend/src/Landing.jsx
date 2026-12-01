import React from 'react'
import { Link } from 'react-router-dom'
import { Icon } from './ui'
import './landing.css'

const features = [
  ['folder', 'Workspaces & projects', 'Keep related work together and separate it from your personal projects.'],
  ['board', 'Kanban boards', 'See what is ready, in progress, and done at a glance.'],
  ['user', 'Team access', 'Manage membership and roles when collaboration is enabled for your environment.'],
  ['clock', 'Calendar & deadlines', 'See dated tasks and upcoming work on a shared visual timeline.'],
  ['board', 'Reports & analytics', 'Compare completion, overdue work, and priority using real task data.'],
  ['chat', 'Task discussions', 'Keep comments attached to tasks when database comments are configured.'],
  ['clock', 'Notifications', 'Review eligible task activity when the notification inbox is enabled.'],
  ['search', 'Global search', 'Find projects, tasks, and workspaces you have permission to access.'],
  ['arrow', 'Task Assistant', 'Review rule-based suggestions from your own assignments.'],
]

const questions = [
  ['What is TeamFlow?', 'TeamFlow helps you plan projects, organize tasks, and track delivery.'],
  ['How do workspaces work?', 'A workspace groups projects, reports, and members. Access is checked by the server.'],
  ['How can I invite team members?', 'When invitations are enabled, an owner or authorized admin can generate an invite link from Team Members.'],
  ['Can I manage personal projects?', 'Yes. Personal Projects remain separate from workspace projects.'],
  ['How are permissions managed?', 'Workspace roles determine access. Personal projects remain private to their owners.'],
  ['How can I track project progress?', 'Reports show task completion, priorities, and due dates based on authorized project data.'],
]

const sections = [['Features', '#features'], ['How it works', '#workflow'], ['FAQ', '#faq']]

function Preview() {
  const columns = [['To Do', 'Plan the launch', 'High', 'AL'], ['In Progress', 'Review the board', 'Medium', 'MK'], ['Done', 'Set up the project', 'Low', 'JW']]
  return <figure className="preview-frame">
    <figcaption><span className="preview-lights" aria-hidden="true"><i /><i /><i /></span>TeamFlow workspace <span>Illustrative preview</span></figcaption>
    <div className="preview-app">
      <aside><strong>Studio workspace</strong><span>Overview</span><span className="preview-active">Projects</span><span>Calendar</span><span>Reports</span></aside>
      <div className="preview-content"><p className="eyebrow">Projects / Website launch</p><h2>Website launch</h2>
        <div className="preview-progress"><span>Project progress</span><progress value="1" max="3" aria-label="Illustrative project progress" /><strong>1 of 3</strong></div>
        <div className="preview-board">{columns.map(([status, title, priority, initials], index) =>
          <section key={status}><p><i className={'preview-dot dot-' + index} />{status} <span>1</span></p>
            <article><strong>{title}</strong><div className="actions"><span className={'badge priority-' + priority.toLowerCase()}>{priority}</span><span className="preview-avatar">{initials}</span></div></article>
          </section>)}</div>
        <div className="preview-deadline"><Icon name="clock" /> Upcoming: design review <span>Example deadline</span></div>
      </div>
    </div>
  </figure>
}

export default function Landing({ signedIn }) {
  const start = signedIn ? '/overview' : '/signup'
  const action = signedIn ? 'Open Dashboard' : 'Get Started'
  const links = sections.map(([label, href]) => <a key={href} href={href}>{label}</a>)
  return <main className="landing" id="home">
    <header className="landing-nav">
      <a className="brand" href="#home"><span className="brand-symbol"><Icon name="board" /></span>TeamFlow</a>
      <nav aria-label="Product navigation">{links}</nav>
      <details className="landing-mobile"><summary>Menu</summary><nav aria-label="Mobile product navigation">{links}
        {!signedIn && <Link to="/login">Sign In</Link>}</nav></details>
      <div className="actions">{!signedIn && <Link className="landing-signin" to="/login">Sign In</Link>}
        <Link className="primary-link" to={start}>{action}<Icon name="arrow" /></Link></div>
    </header>
    <section className="landing-hero">
      <p className="eyebrow"><i className="preview-dot dot-1" /> PROJECT MANAGEMENT, IN FOCUS</p>
      <h1>Plan smarter. Work together.<br /> <span>Deliver on time.</span></h1>
      <p>Bring your projects, tasks, and teams together in one organized workspace. Stay focused, track progress, and achieve more with TeamFlow.</p>
      <div className="actions"><Link className="primary-link" to={start}>{action}<Icon name="arrow" /></Link>
        <a className="secondary-link" href="#features">Explore Features</a></div>
    </section>
    <Preview />
    <section id="features" className="landing-section">
      <p className="eyebrow">Your work, connected</p><h2>Everything in its place.</h2>
      <div className="landing-feature-grid">{features.map(([icon, title, text]) =>
        <article key={title}><span className="symbol"><Icon name={icon} /></span><h3>{title}</h3><p>{text}</p></article>)}</div>
    </section>
    <section id="workflow" className="landing-section">
      <p className="eyebrow">How it works</p><h2>From workspace to delivery.</h2>
      <ol className="landing-steps">{[
        ['Create your workspace', 'Give related projects a home.'],
        ['Invite your team', 'Share a private invitation when enabled.'],
        ['Organize and assign', 'Break projects into tasks and assign eligible members.'],
        ['Track and deliver', 'Review progress, deadlines, and what needs attention.'],
      ].map(([title, text], index) => <li key={title}><span>0{index + 1}</span><h3>{title}</h3><p>{text}</p></li>)}</ol>
    </section>
    <section className="landing-section landing-showcase" aria-label="Product showcase">
      <div><p className="eyebrow">One project, multiple perspectives</p><h2>See the work that matters.</h2>
        <p>Use a board for workflow, Calendar for deadlines, and Reports to understand the work behind your progress.</p></div>
      <div className="panel"><p className="eyebrow">Illustrative report</p><h3>Project completion</h3>
        <ul className="report-list">{[['Website launch', 33], ['Design review', 65], ['Planning', 90]].map(([name, value]) =>
          <li key={name}><span>{name}</span><meter min="0" max="100" value={value} aria-label={name + ' example completion'} /><strong>{value}%</strong></li>)}</ul></div>
    </section>
    <section id="faq" className="landing-section landing-faq"><p className="eyebrow">Questions, answered</p><h2>Frequently asked questions</h2>
      {questions.map(([title, answer]) => <details key={title}><summary>{title}</summary><p>{answer}</p></details>)}</section>
    <section className="landing-cta"><h2>Turn your plans into progress.</h2>
      <p>Organize your work, collaborate with your team, and keep every project moving forward.</p>
      <Link className="primary-link" to={start}>{signedIn ? action : 'Get Started with TeamFlow'}<Icon name="arrow" /></Link>
    </section>
    <footer className="landing-footer"><strong>TeamFlow</strong><nav aria-label="Footer navigation">{links}
      <Link to={signedIn ? '/help' : '/login'}>Help &amp; Support</Link>
      <Link to={signedIn ? '/overview' : '/login'}>{signedIn ? 'Dashboard' : 'Sign In'}</Link>{!signedIn && <Link to="/signup">Get Started</Link>}</nav>
      <small>© {new Date().getFullYear()} TeamFlow</small></footer>
  </main>
}
