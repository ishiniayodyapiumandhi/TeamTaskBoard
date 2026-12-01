export function summarizeProjects(projects) {
  return projects.reduce((totals, project) => ({
    completed: totals.completed + project.completedTasks,
    pending: totals.pending + project.totalTasks - project.completedTasks,
  }), { completed: 0, pending: 0 })
}

export function completionPercent(project) {
  return project.totalTasks ? Math.round(100 * project.completedTasks / project.totalTasks) : 0
}
