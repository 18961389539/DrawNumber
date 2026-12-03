<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import WorkCompareDialog from '../../components/WorkCompareDialog.vue'
import SpecLabel from '../../components/SpecLabel.vue'
import PageHeader from '../../components/PageHeader.vue'
import { useAuthStore } from '../../stores/auth'
import { examStatusLabel, examStatusType, submissionTypeLabel } from '../../utils/labels'

const router = useRouter()
const auth = useAuthStore()
const worksViewMode = ref<'gallery' | 'table'>('gallery')
const compareVisible = ref(false)
const compareWork = ref<any>(null)

function openCompare(w: any) {
  compareWork.value = w
  compareVisible.value = true
}
const mainTab = ref('courses')
const courseFilter = ref('all')
const examFilter = ref('all')
const groupTab = ref('joined')

const myCourses = ref<any[]>([])
const myExams = ref<any[]>([])
const groupData = ref<any>({ allGroups: [], joinedGroups: [], myTopics: [], repliedTopics: [], favoritedTopics: [], allTopics: [] })
const myWorks = ref<any[]>([])
const loading = ref(false)

// Topic creation & reply
const topicForm = ref({ groupId: 1, title: '', content: '', topicType: '话题' })
const replyInputs = ref<Record<number, string>>({})

// Exam taking dialog

async function loadAll() {
  loading.value = true
  try {
    const [cRes, eRes, gRes, wRes] = await Promise.all([
      http.get('/learning/my-courses'),
      http.get('/exams/my'),
      http.get('/learning/groups'),
      http.get('/works?mineOnly=true'),
    ])
    myCourses.value = cRes.data
    myExams.value = eRes.data
    groupData.value = gRes.data
    if (gRes.data.allGroups?.length) topicForm.value.groupId = gRes.data.allGroups[0].id
    myWorks.value = wRes.data
  } finally {
    loading.value = false
  }
}

onMounted(loadAll)

const filteredCourses = computed(() => {
  if (courseFilter.value === 'completed') return myCourses.value.filter((c) => c.progressPercent >= 100)
  if (courseFilter.value === 'favorite') return myCourses.value.filter((c) => c.isFavorite)
  return myCourses.value
})

const filteredExams = computed(() => {
  if (examFilter.value === 'all') return myExams.value
  return myExams.value.filter((e) => e.status === examFilter.value)
})

function openExam(examId: number) {
  router.push(`/exams/${examId}`)
}

async function joinGroup(groupId: number) {
  await http.post(`/learning/groups/${groupId}/join`)
  ElMessage.success('已加入学习小组')
  await loadAll()
}

async function createTopic() {
  if (!topicForm.value.title.trim()) return ElMessage.warning('请输入话题标题')
  await http.post(`/learning/groups/${topicForm.value.groupId}/topics`, topicForm.value)
  ElMessage.success('话题已发布')
  topicForm.value.title = ''
  topicForm.value.content = ''
  await loadAll()
}

async function replyTopic(topicId: number) {
  const txt = replyInputs.value[topicId]
  if (!txt?.trim()) return
  await http.post(`/learning/topics/${topicId}/reply`, { content: txt })
  replyInputs.value[topicId] = ''
  ElMessage.success('回复成功')
  await loadAll()
}

async function toggleFavTopic(topicId: number) {
  await http.post(`/learning/topics/${topicId}/favorite`)
  await loadAll()
}

const currentTopicList = computed(() => {
  if (groupTab.value === 'mine') return groupData.value.myTopics
  if (groupTab.value === 'replied') return groupData.value.repliedTopics
  if (groupTab.value === 'favorited') return groupData.value.favoritedTopics
  return groupData.value.allTopics
})

const stuSummary = computed(() => ({
  enrolled: myCourses.value.filter((c) => c.isEnrolled !== false).length,
  completed: myCourses.value.filter((c) => c.progressPercent >= 100).length,
  unsubmittedExams: myExams.value.filter((e) => e.status === 'unsubmitted').length,
  groups: groupData.value.joinedGroups.length,
}))

const initialLoading = computed(
  () => loading.value && myCourses.value.length === 0 && myExams.value.length === 0,
)

const continueCourse = computed(() => {
  const withTask = myCourses.value.filter((c) => c.continueTaskId)
  const source = withTask.length ? withTask : myCourses.value
  return [...source].sort((a, b) => {
    const at = a.lastStudiedAt ? new Date(a.lastStudiedAt).getTime() : 0
    const bt = b.lastStudiedAt ? new Date(b.lastStudiedAt).getTime() : 0
    if (at !== bt) return bt - at
    return (b.progressPercent || 0) - (a.progressPercent || 0)
  })[0] || null
})

const continueLabel = computed(() => {
  if (!continueCourse.value) return '去找课程'
  if (continueCourse.value.continueMode === 'resume') return '继续上次任务'
  if (continueCourse.value.continueMode === 'next') return '开始下一节'
  return '复习课程'
})

const pendingHomework = computed(() => {
  const total = myCourses.value.reduce((sum, c) => sum + (c.pendingHomeworkCount || 0), 0)
  const first = myCourses.value.find((c) => c.pendingHomeworkCount > 0)
  return {
    total,
    taskId: first?.nextHomeworkTaskId,
    title: first?.nextHomeworkTaskTitle,
    courseTitle: first?.title,
  }
})

const upcomingExam = computed(() => {
  const now = Date.now()
  return myExams.value
    .filter((e) => e.status === 'unsubmitted')
    .map((e) => ({ ...e, dueAt: e.deadlineAt || e.openEndAt }))
    .filter((e) => {
      if (!e.dueAt) return false
      const diff = new Date(e.dueAt).getTime() - now
      return diff >= 0 && diff <= 7 * 86400000
    })
    .sort((a, b) => new Date(a.dueAt).getTime() - new Date(b.dueAt).getTime())[0] || null
})

const statsLine = computed(() => [
  { label: '在学课程', value: stuSummary.value.enrolled },
  { label: '已完成', value: stuSummary.value.completed },
  { label: '待交卷考试', value: stuSummary.value.unsubmittedExams },
  { label: '学习小组', value: stuSummary.value.groups },
])

function formatDue(iso: string) {
  const diff = new Date(iso).getTime() - Date.now()
  if (diff <= 0) return '已截止'
  const hours = Math.floor(diff / 3600000)
  if (hours < 24) return `${Math.max(1, hours)} 小时内`
  return `${Math.ceil(diff / 86400000)} 天内`
}

function goContinue() {
  const c = continueCourse.value
  if (!c) return router.push('/')
  if (c.continueTaskId) return router.push(`/study/${c.continueTaskId}`)
  router.push(`/courses/${c.id}`)
}

function goPendingHomework() {
  const p = pendingHomework.value
  if (p.taskId) return router.push({ path: `/study/${p.taskId}`, query: { tab: 'homework' } })
  mainTab.value = 'courses'
}

function goUpcomingExam() {
  if (upcomingExam.value) return router.push(`/exams/${upcomingExam.value.examId}`)
  mainTab.value = 'exams'
  examFilter.value = 'unsubmitted'
}
</script>

<template>
  <div class="page-container" v-loading="loading && !initialLoading">
    <PageHeader title="我的实训学习中心" spec="[学习中心]">
      <template #actions>
        <el-button v-if="auth.isTeacherOrAdmin" type="primary" @click="router.push('/teacher')">前往教师工作台</el-button>
        <el-button type="primary" plain @click="router.push('/archive')">职业档案与评估报告</el-button>
      </template>
    </PageHeader>

    <el-alert
      v-if="auth.isTeacherOrAdmin"
      class="staff-preview-tip"
      type="info"
      :closable="false"
      show-icon
      title="当前为教师视角"
    >
      学习中心展示学生个人课程与考试数据，教师账号下通常为空；课程管理、试卷批阅与作品反馈请前往教师工作台。
    </el-alert>

    <div v-if="initialLoading" class="section-card">
      <el-skeleton :rows="8" animated />
    </div>

    <template v-else>
    <div class="next-step-card section-card">
      <div class="next-step-main">
        <div class="next-step-eyebrow">下一步</div>
        <template v-if="continueCourse">
          <div class="next-step-title">
            {{ continueLabel }}<span v-if="continueCourse.continueTaskTitle">：{{ continueCourse.continueTaskTitle }}</span>
            <span v-else>：{{ continueCourse.title }}</span>
          </div>
          <div class="next-step-meta">
            {{ continueCourse.title }}
            <template v-if="continueCourse.continueTaskChapterTitle"> · {{ continueCourse.continueTaskChapterTitle }}</template>
            <template v-if="continueCourse.continueTaskSectionTitle"> / {{ continueCourse.continueTaskSectionTitle }}</template>
            · 进度 {{ Math.round(continueCourse.progressPercent || 0) }}%
          </div>
          <div class="next-step-actions">
            <el-button type="primary" @click="goContinue">{{ continueLabel }}</el-button>
            <el-button plain @click="router.push(`/courses/${continueCourse.id}`)">查看课程目录</el-button>
          </div>
        </template>
        <template v-else>
          <div class="next-step-title">还没有在学课程</div>
          <div class="next-step-meta">从课程库选择一门方向开始学习，课程进度会自动记录。</div>
          <div class="next-step-actions">
            <el-button type="primary" @click="router.push('/')">去找课程</el-button>
          </div>
        </template>
      </div>
      <div class="next-step-side">
        <button type="button" class="next-side-item" :class="{ 'is-empty': !pendingHomework.total }" @click="goPendingHomework">
          <span class="next-side-label">待交作业</span>
          <strong class="next-side-value">{{ loading ? '—' : pendingHomework.total }}</strong>
          <span class="next-side-detail">{{ pendingHomework.taskId ? pendingHomework.title : '暂无待交作业' }}</span>
        </button>
        <button type="button" class="next-side-item" :class="{ 'is-empty': !upcomingExam }" @click="goUpcomingExam">
          <span class="next-side-label">即将截止考试</span>
          <strong class="next-side-value">{{ loading ? '—' : upcomingExam ? formatDue(upcomingExam.dueAt) : '暂无' }}</strong>
          <span class="next-side-detail">{{ upcomingExam ? `${upcomingExam.title} · ${upcomingExam.courseName}` : '暂无临近截止考试' }}</span>
        </button>
      </div>
    </div>

    <div class="next-stats">
      <div v-for="s in statsLine" :key="s.label" class="next-stat">
        <strong>{{ loading ? '—' : s.value }}</strong>
        <span>{{ s.label }}</span>
      </div>
    </div>

    <div class="section-card">
      <el-tabs v-model="mainTab">
        <!-- [我的课程] -->
        <el-tab-pane name="courses">
          <template #label>
            <span class="tab-label-full">我的课程 <SpecLabel spec="[我的课程]" /></span>
            <span class="tab-label-short">课程</span>
          </template>
          <div style="margin-bottom: 14px">
            <el-radio-group v-model="courseFilter" size="small">
              <el-radio-button value="all">全部课程</el-radio-button>
              <el-radio-button value="completed">已完成</el-radio-button>
              <el-radio-button value="favorite">已收藏</el-radio-button>
            </el-radio-group>
          </div>
          <el-row :gutter="14">
            <el-col v-for="c in filteredCourses" :key="c.id" :xs="24" :sm="12" :md="8" style="margin-bottom: 14px">
              <el-card shadow="hover">
                <div class="flex-between" style="margin-bottom: 6px">
                  <el-tag size="small">{{ c.code }}</el-tag>
                  <span>
                    <el-tag v-if="c.isEnrolled === false" size="small" type="info">未选课</el-tag>
                    <el-tag v-if="c.isFavorite" size="small" type="warning">★ 已收藏</el-tag>
                  </span>
                </div>
                <h4 style="margin: 4px 0">{{ c.title }}</h4>
                <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">{{ c.teachingPlanName }}</div>
                <el-progress :percentage="Math.round(c.progressPercent)" />
                <div style="margin-top: 10px">
                  <el-button
                    type="primary"
                    size="small"
                    style="width: 100%"
                    :plain="c.progressPercent >= 100"
                    @click="router.push(`/courses/${c.id}`)"
                  >
                    {{ c.progressPercent >= 100 ? '复习课程' : c.progressPercent > 0 ? '继续学习' : '开始学习' }}
                  </el-button>
                </div>
              </el-card>
            </el-col>
          </el-row>
          <el-empty v-if="filteredCourses.length === 0 && !loading" description="当前筛选下暂无课程">
            <el-button size="small" type="primary" plain @click="courseFilter = 'all'">查看全部课程</el-button>
          </el-empty>
        </el-tab-pane>

        <!-- 小组讨论 -->
        <el-tab-pane name="groups">
          <template #label>
            <span class="tab-label-full">小组讨论</span>
            <span class="tab-label-short">讨论</span>
          </template>
          <el-row :gutter="16">
            <el-col :xs="24" :md="9">
              <div class="subtle-box" style="margin-bottom: 12px">
                <h4 style="margin: 0 0 10px">发起新话题</h4>
                <el-select v-model="topicForm.groupId" style="width: 100%; margin-bottom: 8px">
                  <el-option v-for="g in groupData.allGroups" :key="g.id" :label="g.name" :value="g.id" />
                </el-select>
                <el-input v-model="topicForm.title" placeholder="话题标题" style="margin-bottom: 8px" />
                <el-input v-model="topicForm.content" type="textarea" :rows="3" placeholder="分享实训心得或问题..." style="margin-bottom: 8px" />
                <el-button type="primary" size="small" @click="createTopic">发布话题</el-button>
              </div>

              <div class="subtle-box">
                <h4 style="margin: 0 0 10px">实训小组列表</h4>
                <div v-for="g in groupData.allGroups" :key="g.id" class="flex-between" style="padding: 8px 0; border-bottom: 1px dashed var(--border-color)">
                  <div>
                    <div style="font-weight: 600; font-size: 13px">{{ g.name }}</div>
                    <div style="font-size: 12px; color: var(--text-sub)">{{ g.description }}</div>
                  </div>
                  <el-tag v-if="g.joined" size="small" type="success">已加入</el-tag>
                  <el-button v-else size="small" @click="joinGroup(g.id)">加入</el-button>
                </div>
              </div>
            </el-col>

            <el-col :xs="24" :md="15">
              <el-radio-group v-model="groupTab" size="small" style="margin-bottom: 12px">
                <el-radio-button value="joined">我加入的小组话题 ({{ groupData.joinedGroups.length }}组)</el-radio-button>
                <el-radio-button value="mine">我发起的话题 ({{ groupData.myTopics.length }})</el-radio-button>
                <el-radio-button value="replied">我回复的话题 ({{ groupData.repliedTopics.length }})</el-radio-button>
                <el-radio-button value="favorited">我收藏的话题 ({{ groupData.favoritedTopics.length }})</el-radio-button>
              </el-radio-group>

              <div v-for="t in currentTopicList" :key="t.id" class="topic-card">
                <div class="flex-between">
                  <div>
                    <el-tag size="small" style="margin-right: 6px">{{ t.groupName }}</el-tag>
                    <strong>{{ t.title }}</strong>
                  </div>
                  <el-button size="small" text :type="t.isFavorited ? 'warning' : ''" @click="toggleFavTopic(t.id)">
                    {{ t.isFavorited ? '★ 已收藏' : '☆ 收藏' }}
                  </el-button>
                </div>
                <div style="font-size: 13px; color: var(--text-sub); margin: 6px 0">{{ t.content }}</div>
                <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">发起人：{{ t.authorName }}</div>
                <div v-for="r in t.replies" :key="r.id" class="subtle-box" style="padding: 6px 10px; margin-bottom: 4px; font-size: 12px">
                  <strong>{{ r.authorName }}：</strong>{{ r.content }}
                </div>
                <div style="display: flex; gap: 6px; margin-top: 8px">
                  <el-input v-model="replyInputs[t.id]" size="small" placeholder="输入回复内容..." />
                  <el-button size="small" type="primary" @click="replyTopic(t.id)">回复</el-button>
                </div>
              </div>
              <el-empty v-if="currentTopicList.length === 0 && !loading" description="当前分类暂无话题" />
            </el-col>
          </el-row>
        </el-tab-pane>

        <!-- [我的考试] -->
        <el-tab-pane name="exams">
          <template #label>
            <span class="tab-label-full">我的考试 <SpecLabel spec="[我的考试]" /></span>
            <span class="tab-label-short">考试</span>
          </template>
          <div style="margin-bottom: 14px">
            <el-radio-group v-model="examFilter" size="small">
              <el-radio-button value="all">全部考试</el-radio-button>
              <el-radio-button value="ungraded">未批阅</el-radio-button>
              <el-radio-button value="graded">已批阅</el-radio-button>
              <el-radio-button value="unsubmitted">未交卷</el-radio-button>
            </el-radio-group>
          </div>

          <el-table :data="filteredExams" stripe class="desktop-table-only">
            <el-table-column prop="title" label="考试名称" min-width="220" />
            <el-table-column prop="courseName" label="所属课程" min-width="160" />
            <el-table-column prop="examCategory" label="考试类别" width="150" />
            <el-table-column label="状态" width="110">
              <template #default="{ row }">
                <el-tag :type="examStatusType(row.status)">{{ examStatusLabel(row.status) }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column label="成绩反馈" width="120">
              <template #default="{ row }">
                <span v-if="row.status === 'graded'" style="font-weight: 700; color: #16a34a">{{ row.totalScore }} 分</span>
                <span v-else style="color: var(--text-sub)">—</span>
              </template>
            </el-table-column>
            <el-table-column prop="teacherComment" label="教学成绩评估反馈" min-width="200" />
            <el-table-column label="操作" width="120" fixed="right">
              <template #default="{ row }">
                <el-button size="small" :type="row.status === 'unsubmitted' ? 'primary' : 'info'" @click="openExam(row.examId)">
                  {{ row.status === 'unsubmitted' ? '立即答题' : '查看试卷' }}
                </el-button>
              </template>
            </el-table-column>
          </el-table>

          <div class="mobile-cards-only">
            <div v-for="row in filteredExams" :key="row.examId" class="subtle-box">
              <div class="flex-between" style="margin-bottom: 6px">
                <el-tag size="small" :type="examStatusType(row.status)">{{ examStatusLabel(row.status) }}</el-tag>
                <span v-if="row.status === 'graded'" style="font-weight: 700; color: #16a34a">{{ row.totalScore }} 分</span>
              </div>
              <div style="font-weight: 700; font-size: 14px; margin-bottom: 4px">{{ row.title }}</div>
              <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 6px">{{ row.courseName }} · {{ row.examCategory }}</div>
              <div v-if="row.teacherComment" style="font-size: 12px; color: var(--surface-success-text); margin-bottom: 8px">反馈：{{ row.teacherComment }}</div>
              <el-button size="small" style="width: 100%" :type="row.status === 'unsubmitted' ? 'primary' : 'info'" @click="openExam(row.examId)">
                {{ row.status === 'unsubmitted' ? '立即答题' : '查看试卷' }}
              </el-button>
            </div>
          </div>
          <el-empty v-if="filteredExams.length === 0 && !loading" description="当前状态下暂无考试记录">
            <el-button size="small" type="primary" plain @click="examFilter = 'all'">查看全部考试</el-button>
          </el-empty>
        </el-tab-pane>

        <!-- 我的作业与作品反馈 -->
        <el-tab-pane name="works">
          <template #label>
            <span class="tab-label-full">我的作品与预约反馈</span>
            <span class="tab-label-short">作品</span>
          </template>
          <div v-if="myWorks.length" class="flex-between" style="margin-bottom: 12px">
            <span style="font-size: 13px; color: var(--text-sub)">点击作品缩略图可放大查看，支持原图与教师圈点批注图并排对比</span>
            <el-radio-group v-model="worksViewMode" size="small" class="works-view-toggle">
              <el-radio-button value="gallery">画廊视图</el-radio-button>
              <el-radio-button value="table">列表视图</el-radio-button>
            </el-radio-group>
          </div>

          <el-row v-if="worksViewMode === 'gallery' && myWorks.length" :gutter="14">
            <el-col v-for="w in myWorks" :key="w.id" :xs="24" :sm="12" :md="8" style="margin-bottom: 14px">
              <el-card shadow="hover" :body-style="{ padding: '0px' }" style="overflow: hidden; border-radius: 10px">
                <el-image
                  v-if="w.annotationImageDataUrl || w.previewImageUrl"
                  :src="w.annotationImageDataUrl || w.previewImageUrl"
                  :preview-src-list="[w.previewImageUrl, w.annotationImageDataUrl].filter(Boolean)"
                  preview-teleported
                  fit="cover"
                  style="width: 100%; height: 168px; display: block; background: var(--bg-subtle)"
                />
                <div v-else class="subtle-box" style="height: 168px; display: flex; align-items: center; justify-content: center; border: none; border-radius: 0">
                  暂无图像预览
                </div>
                <div style="padding: 12px">
                  <div class="flex-between" style="margin-bottom: 6px">
                    <el-tag size="small" :type="w.submissionType === 'homework' ? 'info' : 'danger'">
                      {{ w.submissionType === 'game_art' ? '游戏美术' : w.submissionType === 'film_animation' ? '影视动画' : '实训作业' }}
                    </el-tag>
                    <el-tag size="small" :type="w.score != null ? 'success' : 'warning'">
                      {{ w.score != null ? `${w.score} 分` : '待评' }}
                    </el-tag>
                  </div>
                  <div style="font-weight: 700; font-size: 14px; margin-bottom: 4px">{{ w.title }}</div>
                  <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">{{ w.courseName }} ｜ v{{ w.version }}</div>
                  <div style="font-size: 12px; color: var(--surface-success-text); min-height: 32px; margin-bottom: 8px">
                    {{ w.teacherFeedback || '等待教师点评...' }}
                  </div>
                  <el-button size="small" type="primary" plain style="width: 100%" @click="openCompare(w)">
                    {{ w.annotationImageDataUrl ? '对比原图与批注' : '查看作品详情' }}
                  </el-button>
                </div>
              </el-card>
            </el-col>
          </el-row>

          <el-table v-else-if="worksViewMode === 'table' && myWorks.length" :data="myWorks" stripe>
            <el-table-column label="作品缩略图" width="110">
              <template #default="{ row }">
                <el-image
                  v-if="row.annotationImageDataUrl || row.previewImageUrl"
                  :src="row.annotationImageDataUrl || row.previewImageUrl"
                  :preview-src-list="[row.previewImageUrl, row.annotationImageDataUrl].filter(Boolean)"
                  preview-teleported
                  fit="cover"
                  style="width: 80px; height: 48px; border-radius: 6px; display: block"
                />
                <span v-else style="color: var(--text-sub)">—</span>
              </template>
            </el-table-column>
            <el-table-column prop="title" label="作品 / 作业名称" min-width="190" />
            <el-table-column prop="courseName" label="所属课程" width="150" />
            <el-table-column label="类型" width="110">
              <template #default="{ row }">{{ submissionTypeLabel(row.submissionType) }}</template>
            </el-table-column>
            <el-table-column label="评分" width="85">
              <template #default="{ row }">{{ row.score != null ? `${row.score} 分` : '待评' }}</template>
            </el-table-column>
            <el-table-column prop="teacherFeedback" label="教师反馈" min-width="200" />
            <el-table-column label="对比" width="110" fixed="right">
              <template #default="{ row }">
                <el-button size="small" type="primary" plain @click="openCompare(row)">大图对比</el-button>
              </template>
            </el-table-column>
          </el-table>
          <el-empty v-if="myWorks.length === 0 && !loading" description="暂无作品或作业记录" :image-size="80" />
        </el-tab-pane>
      </el-tabs>
    </div>
    </template>

    <WorkCompareDialog v-model="compareVisible" :work="compareWork" />

  </div>
</template>

<style scoped>
.staff-preview-tip {
  margin-bottom: 16px;
}
.staff-preview-tip :deep(.el-alert__description) {
  line-height: 1.6;
}
.next-step-card {
  display: flex;
  align-items: stretch;
  gap: 18px;
  flex-wrap: wrap;
  padding: 16px 20px;
}
.next-step-main {
  flex: 1 1 420px;
  min-width: 0;
}
.next-step-eyebrow {
  font-size: 12px;
  font-weight: 700;
  letter-spacing: 0.08em;
  color: var(--brand);
}
.next-step-title {
  font-size: 20px;
  font-weight: 700;
  line-height: 1.45;
  margin: 4px 0 6px;
  color: var(--text-main);
}
.next-step-meta {
  font-size: 13px;
  line-height: 1.6;
  color: var(--text-sub);
  word-break: break-word;
}
.next-step-actions {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  margin-top: 12px;
}
.next-step-side {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 10px;
  flex: 0 1 380px;
  min-width: 280px;
}
.next-side-item {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
  padding: 10px 12px;
  text-align: left;
  font: inherit;
  color: inherit;
  cursor: pointer;
  background: var(--bg-subtle);
  border: 1px solid var(--border-color);
  border-radius: 10px;
  transition: border-color 0.2s ease, transform 0.2s ease;
}
.next-side-item:hover {
  border-color: var(--brand);
  transform: translateY(-1px);
}
.next-side-item.is-empty {
  opacity: 0.72;
}
.next-side-label {
  font-size: 12px;
  color: var(--text-sub);
}
.next-side-value {
  font-size: 20px;
  line-height: 1.2;
  font-weight: 700;
  color: var(--brand);
}
.next-side-item.is-empty .next-side-value {
  color: var(--text-sub);
}
.next-side-detail {
  min-width: 0;
  font-size: 12px;
  color: var(--text-sub);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.next-stats {
  display: flex;
  align-items: center;
  margin: 0 0 16px;
  padding: 8px 4px;
  border-bottom: 1px dashed var(--border-color);
}
.next-stat {
  flex: 1;
  min-width: 0;
  text-align: center;
}
.next-stat + .next-stat {
  border-left: 1px solid var(--border-color);
}
.next-stat strong {
  display: block;
  font-size: 18px;
  color: var(--text-main);
}
.next-stat span {
  font-size: 12px;
  color: var(--text-sub);
}
@media (max-width: 768px) {
  .next-step-card {
    padding: 14px;
    gap: 12px;
  }
  .next-step-title {
    font-size: 18px;
  }
  .next-step-side {
    flex: 1 1 100%;
    min-width: 0;
  }
  .next-stat strong {
    font-size: 16px;
  }
}
.topic-card {
  border: 1px solid var(--border-color);
  border-radius: 8px;
  padding: 12px;
  margin-bottom: 12px;
}
.tab-label-short {
  display: none;
}
@media (max-width: 768px) {
  .works-view-toggle {
    display: none;
  }
  .tab-label-full {
    display: none;
  }
  .tab-label-short {
    display: inline;
  }
}
</style>
