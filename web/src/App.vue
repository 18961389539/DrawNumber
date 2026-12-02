<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { Menu as MenuIcon, Cellphone, Monitor, User, DataAnalysis, Platform, HomeFilled, Sunny, Moon } from '@element-plus/icons-vue'
import { useAuthStore } from './stores/auth'
import { useUiStore } from './stores/ui'

const auth = useAuthStore()
const ui = useUiStore()
const router = useRouter()
const route = useRoute()
const mobileDrawer = ref(false)

const roleLabel = computed(() => {
  if (!auth.user) return ''
  return auth.user.role === 'admin' ? '管理员' : auth.user.role === 'teacher' ? '教师' : '学生'
})

function go(path: string) {
  mobileDrawer.value = false
  router.push(path)
}

function handleLogout() {
  auth.logout()
  router.push('/auth')
}
</script>

<template>
  <div class="app-shell">
    <header class="top-nav no-print">
      <div class="nav-inner">
        <div class="brand" title="XP-Pen Deco Pro MW Gen2 · 9门课程 · 36套实训工程" @click="go('/')">
          <img src="/favicon.svg" alt="数字绘画实训平台" style="width: 26px; height: 26px; display: block" />
          <span class="brand-title">数字绘画实训平台</span>
        </div>

        <nav class="nav-links desktop-only">
          <el-button text :type="route.path === '/' ? 'primary' : ''" @click="go('/')">首页</el-button>
          <el-button text :type="route.path.startsWith('/student') ? 'primary' : ''" @click="go('/student')">
            <el-icon><Monitor /></el-icon>&nbsp;{{ ui.specBadgeMode ? '[学习中心]' : '学习中心' }}
          </el-button>
          <el-button text :type="route.path.startsWith('/mobile') ? 'primary' : ''" @click="go('/mobile')">
            <el-icon><Cellphone /></el-icon>&nbsp;{{ ui.specBadgeMode ? '[手机端]' : '手机端' }}
          </el-button>
          <el-button
            v-if="auth.isTeacherOrAdmin"
            text
            :type="route.path.startsWith('/teacher') ? 'primary' : ''"
            @click="go('/teacher')"
          >
            教师工作台
          </el-button>
          <el-button
            v-if="auth.isTeacherOrAdmin"
            text
            :type="route.path.startsWith('/admin') ? 'primary' : ''"
            @click="go('/admin')"
          >
            <el-icon><DataAnalysis /></el-icon>&nbsp;后台与大数据
          </el-button>
          <el-button text :type="route.path.startsWith('/compliance') ? 'primary' : ''" @click="go('/compliance')">
            <el-icon><Platform /></el-icon>&nbsp;设备模拟/验收
          </el-button>
        </nav>

        <div class="nav-actions">
          <el-tooltip :content="ui.darkStudio ? '切换浅色模式' : '切换美术画室暗色模式'" placement="bottom">
            <el-button size="small" circle @click="ui.toggleDarkStudio">
              <el-icon><Sunny v-if="ui.darkStudio" /><Moon v-else /></el-icon>
            </el-button>
          </el-tooltip>

          <el-tooltip content="切换是否高亮显示标书 [...] 验收原词角标" placement="bottom">
            <el-button
              size="small"
              class="desktop-only"
              :type="ui.specBadgeMode ? 'primary' : 'default'"
              plain
              @click="ui.toggleSpecBadgeMode"
            >
              {{ ui.specBadgeMode ? '验收角标:开' : '验收角标:关' }}
            </el-button>
          </el-tooltip>

          <template v-if="auth.isLoggedIn && auth.user">
            <el-tag size="small" type="success" class="desktop-only">{{ roleLabel }}</el-tag>
            <el-button size="small" class="user-btn" @click="go('/profile')">
              <el-icon><User /></el-icon>&nbsp;<span class="user-name-txt">{{ auth.user.displayName }}</span>
            </el-button>
            <el-button size="small" type="danger" plain class="desktop-only" @click="handleLogout">退出</el-button>
          </template>
          <template v-else>
            <el-button type="primary" size="small" @click="go('/auth')">登录 / 注册</el-button>
          </template>
          <el-button class="tablet-only" text @click="mobileDrawer = true">
            <el-icon :size="20"><MenuIcon /></el-icon>
          </el-button>
        </div>
      </div>
    </header>

    <el-drawer v-model="mobileDrawer" title="平台导航" size="75%">
      <div class="drawer-menu">
        <el-button block @click="go('/')">首页</el-button>
        <el-button block @click="go('/student')">{{ ui.label('[学习中心]') }}</el-button>
        <el-button block @click="go('/mobile')">{{ ui.label('[手机端] 移动学习') }}</el-button>
        <el-button block @click="go('/archive')">{{ ui.label('[学生档案功能] 与评估', '学生职业档案与评估') }}</el-button>
        <el-button v-if="auth.isTeacherOrAdmin" block @click="go('/teacher')">教师端工作台</el-button>
        <el-button v-if="auth.isTeacherOrAdmin" block @click="go('/admin')">后台与大数据分析</el-button>
        <el-button block @click="go('/compliance')">XP-Pen 数位板模拟 / 软著台账</el-button>
        <el-button block @click="ui.toggleDarkStudio">{{ ui.darkStudio ? '切换浅色模式' : '切换画室暗色模式' }}</el-button>
        <el-button block @click="ui.toggleSpecBadgeMode">{{ ui.specBadgeMode ? '关闭验收角标' : '开启验收角标' }}</el-button>
        <el-button v-if="auth.isLoggedIn" block type="primary" plain @click="go('/profile')">个人主页与信息维护</el-button>
        <el-button v-if="auth.isLoggedIn" block type="danger" @click="handleLogout">退出登录</el-button>
        <el-button v-else block type="primary" @click="go('/auth')">登录 / 注册</el-button>
      </div>
    </el-drawer>

    <main class="main-body">
      <router-view />
    </main>

    <!-- 移动端底部 TabBar (<768px) -->
    <nav class="mobile-bottom-bar no-print">
      <button class="tab-btn" :class="{ active: route.path === '/' }" @click="go('/')">
        <el-icon :size="18"><HomeFilled /></el-icon>
        <span>首页</span>
      </button>
      <button class="tab-btn" :class="{ active: route.path.startsWith('/mobile') }" @click="go('/mobile')">
        <el-icon :size="18"><Cellphone /></el-icon>
        <span>手机学习</span>
      </button>
      <button class="tab-btn" :class="{ active: route.path.startsWith('/student') }" @click="go('/student')">
        <el-icon :size="18"><Monitor /></el-icon>
        <span>学习中心</span>
      </button>
      <button class="tab-btn" :class="{ active: route.path.startsWith('/profile') || route.path.startsWith('/archive') }" @click="go(auth.isLoggedIn ? '/profile' : '/auth')">
        <el-icon :size="18"><User /></el-icon>
        <span>{{ auth.isLoggedIn ? '我的' : '登录' }}</span>
      </button>
    </nav>
  </div>
</template>

<style scoped>
.app-shell {
  min-height: 100vh;
  display: flex;
  flex-direction: column;
}
.top-nav {
  position: sticky;
  top: 0;
  z-index: 100;
  height: 58px;
  background: var(--bg-card);
  border-bottom: 1px solid var(--border-color);
  display: flex;
  align-items: center;
}
.nav-inner {
  width: 100%;
  max-width: 1320px;
  margin: 0 auto;
  padding: 0 16px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}
.brand {
  display: flex;
  align-items: center;
  gap: 8px;
  cursor: pointer;
  white-space: nowrap;
}
.brand-title {
  font-size: 16px;
  font-weight: 700;
  color: var(--text-main);
}
.nav-links {
  display: flex;
  align-items: center;
  gap: 2px;
  flex-wrap: nowrap;
  overflow: hidden;
}
.nav-actions {
  display: flex;
  align-items: center;
  gap: 6px;
  white-space: nowrap;
}
.main-body {
  flex: 1;
}
.drawer-menu {
  display: flex;
  flex-direction: column;
  gap: 10px;
}
.drawer-menu .el-button {
  margin-left: 0;
  justify-content: flex-start;
}
.tablet-only {
  display: none;
}
.mobile-bottom-bar {
  display: none;
}
@media (max-width: 1120px) {
  .desktop-only {
    display: none;
  }
  .tablet-only {
    display: inline-flex;
  }
}
@media (max-width: 768px) {
  .nav-inner {
    padding: 0 10px;
  }
  .brand-title {
    font-size: 14px;
  }
  .user-btn {
    display: none;
  }
  .mobile-bottom-bar {
    position: fixed;
    left: 0;
    right: 0;
    bottom: 0;
    z-index: 120;
    height: 58px;
    background: var(--bg-card);
    border-top: 1px solid var(--border-color);
    display: grid;
    grid-template-columns: repeat(4, 1fr);
    padding-bottom: env(safe-area-inset-bottom);
  }
  .tab-btn {
    border: none;
    background: transparent;
    color: var(--text-sub);
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 2px;
    font-size: 11px;
    cursor: pointer;
  }
  .tab-btn.active {
    color: var(--brand);
    font-weight: 600;
  }
}
</style>
