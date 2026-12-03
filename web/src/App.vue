<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { Menu as MenuIcon, Cellphone, Monitor, User, DataAnalysis, Platform, HomeFilled, Sunny, Moon, FolderOpened } from '@element-plus/icons-vue'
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

const isMeRoute = computed(() => route.path.startsWith('/profile'))
const isArchiveRoute = computed(() => route.path.startsWith('/archive'))
const isLearnRoute = computed(
  () =>
    route.path.startsWith('/student') ||
    route.path.startsWith('/courses') ||
    route.path.startsWith('/study') ||
    route.path.startsWith('/exams'),
)

function go(path: string) {
  mobileDrawer.value = false
  router.push(path)
}

function goArchive() {
  go(auth.isLoggedIn ? '/archive' : '/auth?redirect=/archive')
}

function goProfile() {
  go(auth.isLoggedIn ? '/profile' : '/auth')
}

function handleLogout() {
  auth.logout()
  router.push('/auth')
}

function onMeCommand(cmd: string) {
  go(cmd)
}
</script>

<template>
  <div class="app-shell" :class="{ 'is-staff-nav': auth.isTeacherOrAdmin, 'exam-focus': ui.examFocus }">
    <header class="top-nav no-print">
      <div class="nav-inner">
        <div
          class="brand"
          title="数字绘画实训平台"
          role="button"
          tabindex="0"
          aria-label="返回首页"
          @click="go('/')"
          @keydown.enter="go('/')"
          @keydown.space.prevent="go('/')"
        >
          <img src="/favicon.svg" alt="数字绘画实训平台" width="26" height="26" style="display: block" />
          <span class="brand-title">数字绘画实训平台</span>
        </div>

        <nav class="nav-links desktop-only">
          <el-button text :type="route.path === '/' ? 'primary' : ''" @click="go('/')">首页</el-button>
          <el-button text :type="isLearnRoute ? 'primary' : ''" @click="go('/student')">
            <el-icon><Monitor /></el-icon>&nbsp;学习中心
          </el-button>
          <el-dropdown v-if="auth.isLoggedIn" trigger="hover" @command="onMeCommand">
            <el-button text :type="isMeRoute || isArchiveRoute ? 'primary' : ''">
              <el-icon><User /></el-icon>&nbsp;我的
            </el-button>
            <template #dropdown>
              <el-dropdown-menu>
                <el-dropdown-item command="/profile">个人主页</el-dropdown-item>
                <el-dropdown-item command="/archive">学生档案</el-dropdown-item>
              </el-dropdown-menu>
            </template>
          </el-dropdown>
          <el-button v-else text :type="route.path.startsWith('/auth') ? 'primary' : ''" @click="go('/auth')">我的</el-button>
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
          <el-button
            v-if="auth.isTeacherOrAdmin"
            text
            :type="route.path.startsWith('/compliance') ? 'primary' : ''"
            @click="go('/compliance')"
          >
            <el-icon><Platform /></el-icon>&nbsp;设备模拟/验收
          </el-button>
        </nav>

        <div class="nav-actions">
          <el-tag v-if="ui.examFocus" type="warning" size="small">考试进行中</el-tag>
          <el-tooltip v-if="!ui.examFocus" :content="ui.darkStudio ? '切换浅色模式' : '切换美术画室暗色模式'" placement="bottom">
            <el-button size="small" circle aria-label="切换深色 / 浅色模式" @click="ui.toggleDarkStudio">
              <el-icon><Sunny v-if="ui.darkStudio" /><Moon v-else /></el-icon>
            </el-button>
          </el-tooltip>

          <template v-if="auth.isLoggedIn && auth.user">
            <el-tag v-if="!ui.examFocus" size="small" type="success" class="desktop-only">{{ roleLabel }}</el-tag>
            <el-button v-if="!ui.examFocus" size="small" class="user-btn" @click="go('/profile')">
              <el-icon><User /></el-icon>&nbsp;<span class="user-name-txt">{{ auth.user.displayName }}</span>
            </el-button>
            <el-button v-if="!ui.examFocus" size="small" type="danger" plain class="desktop-only" @click="handleLogout">退出</el-button>
          </template>
          <template v-else>
            <el-button type="primary" size="small" @click="go('/auth')">登录 / 注册</el-button>
          </template>
          <el-button class="tablet-only" text aria-label="打开导航菜单" @click="mobileDrawer = true">
            <el-icon :size="20"><MenuIcon /></el-icon>
          </el-button>
        </div>
      </div>
    </header>

    <el-drawer v-model="mobileDrawer" title="平台导航" size="75%">
      <div class="drawer-menu">
        <el-button block @click="go('/')">首页</el-button>
        <el-button block @click="go('/student')">学习中心</el-button>
        <el-button block @click="goArchive">学生档案</el-button>
        <el-button v-if="auth.isLoggedIn" block @click="go('/profile')">个人主页</el-button>
        <el-button v-if="auth.isTeacherOrAdmin" block @click="go('/teacher')">教师工作台</el-button>
        <el-button v-if="auth.isTeacherOrAdmin" block @click="go('/admin')">后台与大数据</el-button>
        <el-button v-if="auth.isTeacherOrAdmin" block @click="go('/compliance')">设备模拟/验收</el-button>
        <el-button class="desktop-preview-link" block @click="go('/mobile')">
          <el-icon><Cellphone /></el-icon>&nbsp;手机布局预览
        </el-button>
        <el-button block @click="ui.toggleDarkStudio">{{ ui.darkStudio ? '切换浅色模式' : '切换画室暗色模式' }}</el-button>
        <el-button v-if="auth.isTeacherOrAdmin" block @click="ui.toggleSpecBadgeMode">
          {{ ui.specBadgeMode ? '关闭验收对照' : '开启验收对照' }}
        </el-button>
        <el-button v-if="auth.isLoggedIn" block type="danger" @click="handleLogout">退出登录</el-button>
        <el-button v-else block type="primary" @click="go('/auth')">登录 / 注册</el-button>
      </div>
    </el-drawer>

    <main class="main-body">
      <router-view />
    </main>

    <nav class="mobile-bottom-bar no-print">
      <button
        class="tab-btn"
        :class="{ active: route.path === '/' }"
        type="button"
        :aria-current="route.path === '/' ? 'page' : undefined"
        @click="go('/')"
      >
        <el-icon :size="18"><HomeFilled /></el-icon>
        <span>首页</span>
      </button>
      <button
        class="tab-btn"
        :class="{ active: isLearnRoute }"
        type="button"
        :aria-current="isLearnRoute ? 'page' : undefined"
        @click="go('/student')"
      >
        <el-icon :size="18"><Monitor /></el-icon>
        <span>学习中心</span>
      </button>
      <button
        class="tab-btn"
        :class="{ active: isArchiveRoute }"
        type="button"
        :aria-current="isArchiveRoute ? 'page' : undefined"
        @click="goArchive"
      >
        <el-icon :size="18"><FolderOpened /></el-icon>
        <span>档案</span>
      </button>
      <button
        class="tab-btn"
        :class="{ active: isMeRoute || (!auth.isLoggedIn && route.path.startsWith('/auth')) }"
        type="button"
        :aria-current="isMeRoute || (!auth.isLoggedIn && route.path.startsWith('/auth')) ? 'page' : undefined"
        @click="goProfile"
      >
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
  flex-shrink: 0;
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
  min-width: 0;
}
.nav-actions {
  display: flex;
  align-items: center;
  gap: 6px;
  white-space: nowrap;
  flex-shrink: 0;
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
.desktop-preview-link {
  display: none;
}

/* 学生日常菜单较短，约 900px 以下收进汉堡菜单，避免 overflow 裁切却不出现入口 */
@media (max-width: 900px) {
  .desktop-only {
    display: none;
  }
  .tablet-only {
    display: inline-flex;
  }
}

/* 教师/管理员菜单更长，提前收起，避免中间宽度被裁切 */
@media (max-width: 1280px) {
  .is-staff-nav .desktop-only {
    display: none;
  }
  .is-staff-nav .tablet-only {
    display: inline-flex;
  }
}

@media (min-width: 769px) {
  .desktop-preview-link {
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
    height: calc(58px + env(safe-area-inset-bottom));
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

.app-shell.exam-focus .nav-links,
.app-shell.exam-focus .tablet-only,
.app-shell.exam-focus .mobile-bottom-bar {
  display: none !important;
}
</style>
