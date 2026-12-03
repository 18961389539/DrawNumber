import { createApp } from 'vue'
import { createPinia } from 'pinia'
import ElementPlus from 'element-plus'
import 'element-plus/dist/index.css'
import 'element-plus/theme-chalk/dark/css-vars.css'
import zhCn from 'element-plus/es/locale/lang/zh-cn'
import {
  Cellphone,
  DataAnalysis,
  FolderOpened,
  HomeFilled,
  Menu as MenuIcon,
  Monitor,
  Moon,
  Picture,
  Platform,
  Sunny,
  User,
} from '@element-plus/icons-vue'
import './style.css'
import App from './App.vue'
import router from './router'
import { useUiStore } from './stores/ui'
import { useAuthStore } from './stores/auth'
import { setUnauthorizedHandler } from './api/http'

const app = createApp(App)
const pinia = createPinia()
app.use(pinia)
app.use(router)
app.use(ElementPlus, { locale: zhCn })

// 仅注册模板中实际使用的图标，避免把整套图标库打进主包。
const icons = {
  Cellphone,
  DataAnalysis,
  FolderOpened,
  HomeFilled,
  MenuIcon,
  Monitor,
  Moon,
  Picture,
  Platform,
  Sunny,
  User,
}
for (const [key, component] of Object.entries(icons)) {
  app.component(key, component)
}

useUiStore(pinia).applyTheme()

setUnauthorizedHandler(() => {
  useAuthStore(pinia).logout()
  const current = router.currentRoute.value
  if (current.path !== '/auth') {
    router.push({ path: '/auth', query: { redirect: current.fullPath } })
  }
})

app.mount('#app')
