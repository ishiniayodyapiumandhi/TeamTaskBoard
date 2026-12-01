import { createContext, useContext } from 'react'

export const WorkspaceScope = createContext('')
export const useWorkspaceScope = () => useContext(WorkspaceScope)
