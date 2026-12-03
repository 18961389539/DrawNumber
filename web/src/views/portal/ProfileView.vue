<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import { examStatusLabel, examStatusType, permissionLabel, submissionTypeLabel } from '../../utils/labels'

const auth = useAuthStore()
const router = useRouter()
const loading = ref(true)
const saving = ref(false)
const pwdSaving = ref(false)
const pane = ref('overview')

const form = ref({ displayName: '', bio: '', departmentId: 1 })
const departments = ref<any[]>([])
const pwdForm = reactive({ currentPassword: '', newPassword: '', confirmPassword: '' })

const myCourses = ref<any[]>([])
const myExams = ref<any[]>([])
const myWorks = ref<any[]>([])
const groupData = ref<any>({ joinedGroups: [], myTopics: [], repliedTopics: [], favoritedTopics: [] })
const staffStats = ref({ courses: 0, students: 0, pendingExams: 0, pendingWorks: 0 })

const roleLabel = computed(() => {
  if (auth.user?.role === 'admin') return '管理员'
  if (auth.user?.role === 'teacher') return '教师'
  return '学生'
})

const myEnrolledCourses = computed(() => myCourses.value.filter((c) => c.isEnrolled !== false))
const summary = computed(() => ({
  courses: myEnrolledCourses.value.length,
  completed: myCourses.value.filter((c) => (c.progressPercent || 0) >= 100).length,
  works: myWorks.value.length,
  examsPending: myExams.value.filter((e) => e.status === 'unsubmitted').length,
  topics: (groupData.value.myTopics?.length || 0) + (groupData.value.repliedTopics?.length || 0),
  groups: groupData.value.joinedGroups?.length || 0,
}))

const recentCourses = computed(() => myEnrolledCourses.value.slice(0, 6))
const recentWorks = computed(() => myWorks.value.slice(0, 6))
const recentExams = computed(() => myExams.value.slice(0, 6))
const myDiscussions = computed(() => {
  const mine = groupData.value.myTopics || []
  const replied = groupData.value.repliedTopics || []
  const seen = new Set<number>()
  const list: any[] = []
  for (const t of [...mine, ...replied]) {
    if (t?.id && !seen.has(t.id)) {
      seen.add(t.id)
      list.push(t)
    }
  }
  return list.slice(0, 6)
})

async function loadStaffStats() {
  const [cRes, eRes, wRes] = await Promise.all([
    http.get('/courses', { params: { teachingOnly: true } }),
    http.get('/exams/records/all', { params: { status: 'ungraded' } }),
    http.get('/works', { params: { status: 'pending' } }),
  ])
  const courses = cRes.data || []
  staffStats.value = {
    courses: courses.length,
    students: courses.reduce((sum: number, c: any) => sum + (c.studentCount || 0), 0),
    pendingExams: (eRes.data || []).length,
    pendingWorks: (wRes.data || []).length,
  }
}

async function loadAll() {
  loading.value = true
  try {
    const me = await http.get('/auth/me')
    form.value.displayName = me.data.displayName
    form.value.bio = me.data.bio || ''
    form.value.departmentId = me.data.departmentId
    departments.value = me.data.departments || []

    if (auth.isTeacherOrAdmin) {
      await loadStaffStats()
      return
    }

    const [cRes, eRes, gRes, wRes] = await Promise.all([
      http.get('/learning/my-courses'),
      http.get('/exams/my'),
      http.get('/learning/groups'),
      http.get('/works?mineOnly=true'),
    ])
    myCourses.value = cRes.data || []
    myExams.value = eRes.data || []
    groupData.value = gRes.data || { joinedGroups: [], myTopics: [], repliedTopics: [], favoritedTopics: [] }
    myWorks.value = wRes.data || []
  } finally {
    loading.value = false
  }
}

onMounted(loadAll)

async function saveProfile() {
  saving.value = true
  try {
    await http.put('/auth/profile', form.value)
    await auth.refreshMe()
    ElMessage.success('个人资料已保存')
  } finally {
    saving.value = false
  }
}

async function onAvatarChange(ev: Event) {
  const input = ev.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  const fd = new FormData()
  fd.append('file', file)
  await http.post('/auth/avatar', fd)
  await auth.refreshMe()
  ElMessage.success('头像已更新')
  input.value = ''
}

async function changePassword() {
  if (!pwdForm.currentPassword || !pwdForm.newPassword) {
    ElMessage.warning('请输入当前密码和新密码')
    return
  }
  if (pwdForm.newPassword.length < 6) {
    ElMessage.warning('新密码至少 6 位')
    return
  }
  if (pwdForm.newPassword !== pwdForm.confirmPassword) {
    ElMessage.warning('两次输入的新密码不一致')
    return
  }
  pwdSaving.value = true
  try {
    await http.post('/auth/password', {
      currentPassword: pwdForm.currentPassword,
      newPassword: pwdForm.newPassword,
    })
    ElMessage.success('密码已更新')
    pwdForm.currentPassword = ''
    pwdForm.newPassword = ''
    pwdForm.confirmPassword = ''
  } finally {
    pwdSaving.value = false
  }
}
</script>

<template>
  <div class="page-container profile-page" v-loading="loading">
    <div style="margin-bottom: 12px">
      <el-breadcrumb separator="/">
        <el-breadcrumb-item :to="{ path: '/' }">首页</el-breadcrumb-item>
        <el-breadcrumb-item>我的</el-breadcrumb-item>
      </el-breadcrumb>
    </div>

    <div class="section-card profile-hero">
      <el-avatar :size="72" :src="auth.user?.avatarUrl || undefined">
        {{ auth.user?.displayName?.slice(0, 1) }}
      </el-avatar>
      <div class="hero-meta">
        <div class="hero-name">
          {{ auth.user?.displayName }}
          <el-tag size="small" type="success">{{ roleLabel }}</el-tag>
          <el-tag size="small">{{ permissionLabel(auth.user?.studentPermission) }}</el-tag>
        </div>
        <div class="hero-sub">{{ auth.user?.username }} ｜ {{ auth.user?.email }} ｜ {{ auth.user?.departmentName || '未填写院系' }}</div>
        <div v-if="auth.user?.bio" class="hero-bio">{{ auth.user.bio }}</div>
      </div>
      <el-button plain @click="pane = 'settings'">编辑资料 / 修改密码</el-button>
    </div>

    <el-tabs v-model="pane">
      <el-tab-pane :label="auth.isTeacherOrAdmin ? '教学概览' : '学习概览'" name="overview">
        <template v-if="auth.isTeacherOrAdmin">
          <el-row :gutter="12" style="margin-bottom: 16px">
            <el-col :xs="12" :sm="8" :md="6">
              <div class="stat-box" @click="router.push('/teacher')">
                <div class="stat-num">{{ staffStats.courses }}</div>
                <div class="stat-label">在教课程</div>
              </div>
            </el-col>
            <el-col :xs="12" :sm="8" :md="6">
              <div class="stat-box" @click="router.push('/archive')">
                <div class="stat-num">{{ staffStats.students }}</div>
                <div class="stat-label">覆盖学员</div>
              </div>
            </el-col>
            <el-col :xs="12" :sm="8" :md="6">
              <div class="stat-box" @click="router.push('/teacher')">
                <div class="stat-num">{{ staffStats.pendingExams }}</div>
                <div class="stat-label">待批阅试卷</div>
              </div>
            </el-col>
            <el-col :xs="12" :sm="8" :md="6">
              <div class="stat-box" @click="router.push('/teacher')">
                <div class="stat-num">{{ staffStats.pendingWorks }}</div>
                <div class="stat-label">待批改作品</div>
              </div>
            </el-col>
          </el-row>

          <el-row :gutter="16">
            <el-col :xs="24" :md="14">
              <div class="section-card">
                <h3 style="margin-top: 0">教学快捷入口</h3>
                <div class="staff-links">
                  <div class="staff-link" @click="router.push('/teacher')">
                    <div>
                      <div class="list-title">课程与题库管理</div>
                      <div class="list-sub">创建课程、上传工程包、组卷与发布考试</div>
                    </div>
                    <span class="staff-arrow">→</span>
                  </div>
                  <div class="staff-link" @click="router.push('/teacher')">
                    <div>
                      <div class="list-title">试卷批阅</div>
                      <div class="list-sub">查看待批阅试卷并录入教学反馈</div>
                    </div>
                    <span class="staff-arrow">→</span>
                  </div>
                  <div class="staff-link" @click="router.push('/teacher')">
                    <div>
                      <div class="list-title">作品批改与圈点</div>
                      <div class="list-sub">对游戏美术、影视动画作品进行批注打分</div>
                    </div>
                    <span class="staff-arrow">→</span>
                  </div>
                  <div class="staff-link" @click="router.push('/archive')">
                    <div>
                      <div class="list-title">学生档案与五维评估</div>
                      <div class="list-sub">查看学习档案、评估结果并导出 PDF 报告</div>
                    </div>
                    <span class="staff-arrow">→</span>
                  </div>
                </div>
              </div>
            </el-col>
            <el-col :xs="24" :md="10">
              <div class="section-card">
                <h3 style="margin-top: 0">账号与安全</h3>
                <p class="list-sub">
                  当前登录角色：{{ roleLabel }}。可在「资料与安全」中更新头像、个人简介与登录密码。
                </p>
                <el-button plain @click="pane = 'settings'">编辑资料 / 修改密码</el-button>
                <div v-if="auth.isAdmin" class="subtle-box" style="margin-top: 14px; font-size: 13px">
                  管理员可前往「后台与大数据」查看平台运营数据、公告与教务管理。
                </div>
              </div>
            </el-col>
          </el-row>
        </template>

        <template v-else>
        <el-row :gutter="12" style="margin-bottom: 16px">
          <el-col :xs="12" :sm="8" :md="4">
            <div class="stat-box" @click="router.push('/student')">
              <div class="stat-num">{{ summary.courses }}</div>
              <div class="stat-label">在学课程</div>
            </div>
          </el-col>
          <el-col :xs="12" :sm="8" :md="4">
            <div class="stat-box">
              <div class="stat-num">{{ summary.completed }}</div>
              <div class="stat-label">已完成课程</div>
            </div>
          </el-col>
          <el-col :xs="12" :sm="8" :md="4">
            <div class="stat-box" @click="router.push('/student')">
              <div class="stat-num">{{ summary.works }}</div>
              <div class="stat-label">作业 / 作品</div>
            </div>
          </el-col>
          <el-col :xs="12" :sm="8" :md="4">
            <div class="stat-box" @click="router.push('/student')">
              <div class="stat-num">{{ summary.examsPending }}</div>
              <div class="stat-label">待交考试</div>
            </div>
          </el-col>
          <el-col :xs="12" :sm="8" :md="4">
            <div class="stat-box" @click="router.push('/student')">
              <div class="stat-num">{{ summary.topics }}</div>
              <div class="stat-label">讨论参与</div>
            </div>
          </el-col>
          <el-col :xs="12" :sm="8" :md="4">
            <div class="stat-box" @click="router.push('/archive')">
              <div class="stat-num">{{ summary.groups }}</div>
              <div class="stat-label">已加入小组</div>
            </div>
          </el-col>
        </el-row>

        <el-row :gutter="16">
          <el-col :xs="24" :md="12">
            <div class="section-card">
              <div class="flex-between" style="margin-bottom: 10px">
                <h3 style="margin: 0">我的课程</h3>
                <el-button text size="small" @click="router.push('/student')">全部课程</el-button>
              </div>
              <div v-if="recentCourses.length" class="list-stack">
                <div v-for="c in recentCourses" :key="c.id" class="list-row" @click="router.push(`/courses/${c.id}`)">
                  <div>
                    <div class="list-title">{{ c.title || c.courseTitle }}</div>
                    <div class="list-sub">进度 {{ Math.round(c.progressPercent || 0) }}%</div>
                  </div>
                  <el-progress :percentage="Math.round(c.progressPercent || 0)" style="width: 120px" />
                </div>
              </div>
              <el-empty v-else description="还没有加入课程" :image-size="72">
                <el-button type="primary" @click="router.push('/')">去选课</el-button>
              </el-empty>
            </div>
          </el-col>
          <el-col :xs="24" :md="12">
            <div class="section-card">
              <div class="flex-between" style="margin-bottom: 10px">
                <h3 style="margin: 0">作业与作品</h3>
                <el-button text size="small" @click="router.push('/archive')">查看档案</el-button>
              </div>
              <div v-if="recentWorks.length" class="work-grid">
                <div v-for="w in recentWorks" :key="w.id" class="work-card">
                  <el-image
                    v-if="w.previewImageUrl || w.annotationImageDataUrl"
                    :src="w.annotationImageDataUrl || w.previewImageUrl"
                    fit="cover"
                    class="work-cover"
                  />
                  <div v-else class="work-cover placeholder">暂无预览</div>
                  <div class="work-info">
                    <el-tag size="small">{{ submissionTypeLabel(w.submissionType) }}</el-tag>
                    <div class="list-title">{{ w.title }}</div>
                    <div class="list-sub">{{ w.score != null ? `${w.score} 分` : '待评' }}</div>
                  </div>
                </div>
              </div>
              <el-empty v-else description="还没有提交作业或作品" :image-size="72" />
            </div>
          </el-col>
        </el-row>

        <el-row :gutter="16">
          <el-col :xs="24" :md="12">
            <div class="section-card">
              <div class="flex-between" style="margin-bottom: 10px">
                <h3 style="margin: 0">我的考试</h3>
                <el-button text size="small" @click="router.push('/student')">去考试</el-button>
              </div>
              <div v-if="recentExams.length" class="list-stack">
                <div v-for="e in recentExams" :key="e.examId || e.id" class="list-row" @click="router.push(`/exams/${e.examId || e.id}`)">
                  <div>
                    <div class="list-title">{{ e.title || e.examTitle }}</div>
                    <div class="list-sub">{{ e.status === 'graded' ? `得分 ${e.totalScore} 分` : '点击进入试卷' }}</div>
                  </div>
                  <el-tag size="small" :type="examStatusType(e.status)">{{ examStatusLabel(e.status) }}</el-tag>
                </div>
              </div>
              <el-empty v-else description="暂无考试记录" :image-size="72" />
            </div>
          </el-col>
          <el-col :xs="24" :md="12">
            <div class="section-card">
              <div class="flex-between" style="margin-bottom: 10px">
                <h3 style="margin: 0">讨论与学习小组</h3>
                <el-button text size="small" @click="router.push('/student')">进入讨论</el-button>
              </div>
              <div v-if="myDiscussions.length" class="list-stack">
                <div v-for="t in myDiscussions" :key="t.id" class="list-row">
                  <div>
                    <div class="list-title">{{ t.title }}</div>
                    <div class="list-sub">{{ t.groupName || t.topicType || '学习讨论' }}</div>
                  </div>
                </div>
              </div>
              <el-empty v-else description="还没有参与讨论" :image-size="72" />
            </div>
          </el-col>
        </el-row>
        </template>
      </el-tab-pane>

      <el-tab-pane label="资料与安全" name="settings">
        <el-row :gutter="16">
          <el-col :xs="24" :md="14">
            <div class="section-card">
              <h3 style="margin-top: 0">编辑个人资料</h3>
              <div style="display: flex; align-items: center; gap: 18px; margin-bottom: 20px; flex-wrap: wrap">
                <el-avatar :size="64" :src="auth.user?.avatarUrl || undefined">
                  {{ auth.user?.displayName?.slice(0, 1) }}
                </el-avatar>
                <label class="el-button el-button--small el-button--primary is-plain" style="cursor: pointer">
                  上传新头像（支持 JPG / GIF / PNG）
                  <input type="file" accept=".jpg,.jpeg,.gif,.png" style="display: none" @change="onAvatarChange" />
                </label>
              </div>
              <el-form label-width="110px">
                <el-form-item label="姓名 / 昵称">
                  <el-input v-model="form.displayName" />
                </el-form-item>
                <el-form-item label="所属部门/院系">
                  <el-select v-model="form.departmentId" style="width: 100%">
                    <el-option v-for="d in departments" :key="d.id" :label="d.name" :value="d.id" />
                  </el-select>
                </el-form-item>
                <el-form-item label="个人简介">
                  <el-input v-model="form.bio" type="textarea" :rows="3" />
                </el-form-item>
                <el-form-item>
                  <el-button type="primary" :loading="saving" @click="saveProfile">保存资料</el-button>
                </el-form-item>
              </el-form>
            </div>
          </el-col>
          <el-col :xs="24" :md="10">
            <div class="section-card">
              <h3 style="margin-top: 0">修改登录密码</h3>
              <el-form label-position="top">
                <el-form-item label="当前密码">
                  <el-input v-model="pwdForm.currentPassword" type="password" show-password autocomplete="current-password" />
                </el-form-item>
                <el-form-item label="新密码（至少 6 位）">
                  <el-input v-model="pwdForm.newPassword" type="password" show-password autocomplete="new-password" />
                </el-form-item>
                <el-form-item label="确认新密码">
                  <el-input v-model="pwdForm.confirmPassword" type="password" show-password autocomplete="new-password" />
                </el-form-item>
                <el-button type="primary" :loading="pwdSaving" @click="changePassword">更新密码</el-button>
              </el-form>
            </div>
          </el-col>
        </el-row>
      </el-tab-pane>
    </el-tabs>
  </div>
</template>

<style scoped>
.profile-hero {
  display: flex;
  align-items: center;
  gap: 16px;
  flex-wrap: wrap;
  margin-bottom: 16px;
}
.hero-meta {
  flex: 1;
  min-width: 220px;
}
.hero-name {
  font-weight: 700;
  font-size: 20px;
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}
.hero-sub,
.hero-bio,
.list-sub {
  color: var(--text-sub);
  font-size: 13px;
  margin-top: 4px;
}
.stat-box {
  background: var(--bg-card);
  border: 1px solid var(--border-color);
  border-radius: 10px;
  padding: 14px 8px;
  text-align: center;
  cursor: pointer;
}
.stat-num {
  font-size: 22px;
  font-weight: 700;
  color: var(--brand);
}
.stat-label {
  font-size: 12px;
  color: var(--text-sub);
  margin-top: 4px;
}
.list-stack {
  display: flex;
  flex-direction: column;
  gap: 8px;
}
.list-row {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 12px;
  padding: 8px 0;
  border-bottom: 1px dashed var(--border-color);
  cursor: pointer;
}
.list-title {
  font-weight: 600;
  font-size: 14px;
}
.work-grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 10px;
}
.work-card {
  border: 1px solid var(--border-color);
  border-radius: 8px;
  overflow: hidden;
  background: var(--bg-subtle);
}
.work-cover {
  width: 100%;
  height: 88px;
  display: block;
}
.work-cover.placeholder {
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 12px;
  color: var(--text-sub);
}
.work-info {
  padding: 8px;
}
.staff-links {
  display: flex;
  flex-direction: column;
  gap: 8px;
}
.staff-link {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 12px 14px;
  border: 1px solid var(--border-color);
  border-radius: 8px;
  cursor: pointer;
  transition: border-color 0.2s ease, background-color 0.2s ease;
}
.staff-link:hover {
  border-color: var(--brand);
  background: var(--bg-subtle);
}
.staff-arrow {
  color: var(--brand);
  font-size: 16px;
}
</style>
