import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '../stores/auth'

const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', name: 'home', component: () => import('../views/portal/HomeView.vue') },
    { path: '/auth', name: 'auth', component: () => import('../views/portal/AuthView.vue') },
    { path: '/profile', name: 'profile', component: () => import('../views/portal/ProfileView.vue'), meta: { requiresAuth: true } },
    { path: '/mobile', name: 'mobile', component: () => import('../views/portal/MobileView.vue') },
    { path: '/mobile/course/:id', name: 'mobile-course', component: () => import('../views/portal/MobileView.vue') },
    { path: '/courses/:id', name: 'course-detail', component: () => import('../views/learning/CourseDetailView.vue') },
    { path: '/study/:taskId', name: 'task-study', component: () => import('../views/learning/TaskStudyView.vue'), meta: { requiresAuth: true } },
    { path: '/student', name: 'student', component: () => import('../views/student/StudentCenterView.vue'), meta: { requiresAuth: true } },
    { path: '/exams/:examId', name: 'exam-take', component: () => import('../views/student/ExamTakeView.vue'), meta: { requiresAuth: true } },
    { path: '/archive/:userId?', name: 'archive', component: () => import('../views/student/StudentArchiveView.vue'), meta: { requiresAuth: true } },
    { path: '/teacher', name: 'teacher', component: () => import('../views/teacher/TeacherWorkspaceView.vue'), meta: { requiresAuth: true, roles: ['teacher', 'admin'] } },
    { path: '/admin', name: 'admin', component: () => import('../views/admin/AdminDashboardView.vue'), meta: { requiresAuth: true, roles: ['admin', 'teacher'] } },
    { path: '/compliance', name: 'compliance', component: () => import('../views/compliance/HardwareAndComplianceView.vue'), meta: { requiresAuth: true, roles: ['teacher', 'admin'] } },
  ],
})

router.beforeEach((to, _from, next) => {
  const auth = useAuthStore()
  if (to.meta.requiresAuth && !auth.isLoggedIn) {
    next({ path: '/auth', query: { redirect: to.fullPath } })
    return
  }
  const roles = to.meta.roles as string[] | undefined
  if (roles && auth.user && !roles.includes(auth.user.role)) {
    next('/')
    return
  }
  next()
})

export default router
