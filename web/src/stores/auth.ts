import { defineStore } from 'pinia'
import http from '../api/http'

export interface UserInfo {
  id: number
  username: string
  email: string
  displayName: string
  role: 'student' | 'teacher' | 'admin'
  studentPermission: string
  departmentId: number
  departmentName?: string
  avatarUrl?: string
  bio?: string
}

export const useAuthStore = defineStore('auth', {
  state: () => ({
    token: localStorage.getItem('dp_token') || '',
    user: (() => {
      try {
        const raw = localStorage.getItem('dp_user')
        return raw ? (JSON.parse(raw) as UserInfo) : null
      } catch {
        return null
      }
    })(),
  }),
  getters: {
    isLoggedIn: (s) => !!s.token && !!s.user,
    isTeacherOrAdmin: (s) => s.user?.role === 'teacher' || s.user?.role === 'admin',
    isAdmin: (s) => s.user?.role === 'admin',
  },
  actions: {
    setSession(token: string, user: UserInfo) {
      this.token = token
      this.user = user
      localStorage.setItem('dp_token', token)
      localStorage.setItem('dp_user', JSON.stringify(user))
    },
    logout() {
      this.token = ''
      this.user = null
      localStorage.removeItem('dp_token')
      localStorage.removeItem('dp_user')
    },
    async login(account: string, password: string) {
      const { data } = await http.post('/auth/login', { account, password })
      this.setSession(data.token, data.user)
      return data.user as UserInfo
    },
    async refreshMe() {
      if (!this.token) return null
      const { data } = await http.get('/auth/me')
      this.user = data
      localStorage.setItem('dp_user', JSON.stringify(data))
      return data
    },
  },
})
