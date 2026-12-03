import axios from 'axios'
import { ElMessage } from 'element-plus'

const http = axios.create({
  baseURL: '/api',
  timeout: 20000,
})

type UnauthorizedHandler = () => void
let onUnauthorized: UnauthorizedHandler | null = null

export function setUnauthorizedHandler(handler: UnauthorizedHandler) {
  onUnauthorized = handler
}

http.interceptors.request.use((config) => {
  const token = localStorage.getItem('dp_token')
  if (token) {
    config.headers.Authorization = `Bearer ${token}`
  }
  return config
})

http.interceptors.response.use(
  (res) => res,
  (err) => {
    const status = err?.response?.status
    const url = String(err?.config?.url || '')
    const isLoginRequest = url.includes('/auth/login')
    const msg = err?.response?.data?.message || err.message || '请求失败'

    if (status === 401 && !isLoginRequest) {
      localStorage.removeItem('dp_token')
      localStorage.removeItem('dp_user')
      onUnauthorized?.()
    }

    // 登录失败改由表单展示字段错误，避免重复弹出 Toast
    if (!(isLoginRequest && status === 401)) {
      ElMessage.error(msg)
    }
    return Promise.reject(err)
  },
)

export default http
