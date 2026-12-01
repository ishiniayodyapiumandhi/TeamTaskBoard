export function taskRecommendations(tasks, today, through) {
  return tasks.filter(task => task.status !== 'Done' &&
      (task.priority === 'High' || task.dueDate && task.dueDate <= through))
    .map(task => ({ ...task, reason: !task.dueDate || task.dueDate > through ? 'High priority' :
      task.dueDate < today ? 'Overdue' : task.dueDate === today ? 'Due today' : 'Due within seven days',
    suggestedPriority: task.dueDate && task.dueDate <= today ? 'High' : task.priority }))
    .sort((left, right) => (left.dueDate ?? '9999-12-31').localeCompare(right.dueDate ?? '9999-12-31') || left.id - right.id)
}
