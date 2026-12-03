<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import SpecLabel from '../../components/SpecLabel.vue'
import { activityTypeLabel, taskTypeLabel, noteContent } from '../../utils/labels'
import { downloadCourseFile } from '../../utils/download'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()

const loading = ref(true)
const loadError = ref('')
const activeTab = ref('catalog')
const detail = ref<any>(null)
const newTopic = ref({ title: '', content: '', topicType: '话题' })

const courseId = computed(() => Number(route.params.id))

async function loadDetail() {
  loading.value = true
  loadError.value = ''
  try {
    const { data } = await http.get(`/courses/${courseId.value}`)
    detail.value = data
  } catch {
    loadError.value = '课程加载失败，请稍后重试'
    detail.value = null
  } finally {
    loading.value = false
  }
}

onMounted(loadDetail)

async function enrollCourse() {
  if (!auth.isLoggedIn) return router.push({ path: '/auth', query: { redirect: route.fullPath } })
  await http.post(`/courses/${courseId.value}/enroll`)
  ElMessage.success('已加入课程学习')
  await loadDetail()
}

async function toggleFavorite() {
  if (!auth.isLoggedIn) return router.push({ path: '/auth', query: { redirect: route.fullPath } })
  const { data } = await http.post(`/courses/${courseId.value}/favorite`)
  ElMessage.success(data.isFavorite ? '已收藏该课程' : '已取消收藏')
  await loadDetail()
}

function startTask(taskId: number) {
  if (!auth.isLoggedIn) return router.push({ path: '/auth', query: { redirect: `/study/${taskId}` } })
  router.push(`/study/${taskId}`)
}

function isTaskCompleted(taskId: number) {
  return detail.value?.myMembership?.completedTaskIds?.includes(taskId)
}

function nextIncompleteTaskId(): number | undefined {
  const tasks = detail.value?.tasks || []
  const next = tasks.find((t: any) => !isTaskCompleted(t.id))
  return next?.id ?? tasks[0]?.id
}

const nextTaskId = computed(() => nextIncompleteTaskId())
const isEnrolled = computed(() => Boolean(detail.value?.myMembership?.isEnrolled))
const allTasksCompleted = computed(() => {
  const tasks = detail.value?.tasks || []
  return tasks.length > 0 && tasks.every((t: any) => isTaskCompleted(t.id))
})
const startButtonLabel = computed(() => {
  const m = detail.value?.myMembership
  const progress = Number(m?.progressPercent ?? m?.ProgressPercent ?? 0)
  const hasProgress = progress > 0 || (m?.completedTaskIds?.length || 0) > 0
  if (isEnrolled.value || hasProgress) {
    return allTasksCompleted.value ? '复习课程（已完成）' : `继续下一节（进度 ${progress}%）`
  }
  return '开始学习'
})

function displayTaskTitle(task: any) {
  const courseTitle = detail.value?.course?.title || ''
  const title = task?.taskTitle || ''
  if (courseTitle && title.startsWith(courseTitle)) {
    return title.slice(courseTitle.length).replace(/^\s*[-—·|｜:：]\s*/, '')
  }
  return title
}

function downloadFile(fileId: number) {
  if (!auth.isLoggedIn) {
    router.push({ path: '/auth', query: { redirect: route.fullPath } })
    return
  }
  downloadCourseFile(fileId)
}

function acceptanceTagType(status: string) {
  if (status === '已验收') return 'success'
  if (status === '正式资源') return 'primary'
  if (status === '模拟资源') return 'info'
  return 'warning'
}

async function postDiscussion() {
  if (!auth.isLoggedIn) return router.push({ path: '/auth', query: { redirect: route.fullPath } })
  if (!newTopic.value.title.trim()) return ElMessage.warning('请输入讨论标题')
  // Use first group of course or group 1
  const grpRes = await http.get('/learning/groups')
  const grp = grpRes.data.allGroups.find((g: any) => g.courseId === courseId.value) || grpRes.data.allGroups[0]
  if (!grp) return ElMessage.warning('暂无关联讨论小组')
  await http.post(`/learning/groups/${grp.id}/topics`, newTopic.value)
  ElMessage.success('话题已发布到课程讨论区')
  newTopic.value = { title: '', content: '', topicType: '话题' }
  await loadDetail()
}
</script>

<template>
  <div class="page-container" v-loading="loading">
    <div v-if="loadError && !detail" class="section-card">
      <el-empty :description="loadError">
        <el-button type="primary" @click="loadDetail">重新加载</el-button>
        <el-button @click="router.push('/')">返回首页</el-button>
      </el-empty>
    </div>
    <template v-else-if="detail">
      <div class="flex-between" style="margin-bottom: 12px">
        <el-breadcrumb separator="/">
          <el-breadcrumb-item :to="{ path: '/' }">首页</el-breadcrumb-item>
          <el-breadcrumb-item :to="{ path: '/student' }">学习中心</el-breadcrumb-item>
          <el-breadcrumb-item>{{ detail.course.title }}</el-breadcrumb-item>
        </el-breadcrumb>
        <el-button size="small" text @click="router.back()">← 返回上一页</el-button>
      </div>

      <!-- [课程基本信息] -->
      <div class="section-card">
        <div class="course-header-grid">
          <img :src="detail.course.coverUrl" class="detail-cover" :alt="detail.course.title" />
          <div style="flex: 1; min-width: 240px">
            <div style="display: flex; gap: 8px; flex-wrap: wrap; margin-bottom: 8px">
              <SpecLabel spec="[课程基本信息]" />
              <el-tag type="info">分类：{{ detail.course.category }}</el-tag>
              <el-tag type="success">类型：{{ detail.course.courseType }}</el-tag>
              <el-tag v-if="!detail.course.isPublished" type="warning">未发布预览状态</el-tag>
            </div>
            <h1 style="margin: 0 0 8px; font-size: 24px">{{ detail.course.title }}</h1>
            <div style="font-size: 14px; color: var(--text-sub); margin-bottom: 6px">
              <strong>教学计划名称：</strong>{{ detail.course.teachingPlanName }} ｜ <strong>主讲导师：</strong>{{ detail.course.teacherName }} ｜ <strong>最低学时：</strong>{{ detail.course.requiredHours }} 小时
            </div>
            <p style="font-size: 13px; color: var(--text-sub); line-height: 1.6; margin: 8px 0 14px">{{ detail.course.description }}</p>
            <div style="display: flex; gap: 10px; flex-wrap: wrap; align-items: center">
              <el-button type="primary" :disabled="!nextTaskId" @click="nextTaskId && startTask(nextTaskId)">
                {{ startButtonLabel }}
              </el-button>
              <el-button v-if="!isEnrolled" plain type="success" @click="enrollCourse">加入课程</el-button>
              <el-button plain :type="detail.myMembership?.isFavorite ? 'warning' : ''" @click="toggleFavorite">
                {{ detail.myMembership?.isFavorite ? '★ 已收藏课程' : '☆ 收藏课程' }}
              </el-button>
            </div>
          </div>
          <div class="qr-box">
            <img :src="detail.course.qrCodeDataUri" alt="课程二维码" style="width: 112px; height: 112px; background: #fff; padding: 4px; border-radius: 6px" />
            <div style="font-size: 12px; color: var(--text-sub); margin-top: 4px">课程二维码（手机扫码学习）</div>
          </div>
        </div>
      </div>

      <!-- 在学课程其余模块：[课程目录] [讨论区] [资料区] [学生动态] [笔记区] -->
      <div class="section-card">
        <el-tabs v-model="activeTab">
          <el-tab-pane name="catalog">
            <template #label>
              <span class="tab-label-full">课程目录 <SpecLabel spec="[课程目录]" /></span>
              <span class="tab-label-short">目录</span>
            </template>
            <el-table :data="detail.tasks" stripe class="desktop-table-only">
              <el-table-column prop="chapterTitle" label="章 / 节" min-width="200">
                <template #default="{ row }">
                  <div><strong>{{ row.chapterTitle }}</strong></div>
                  <div style="font-size: 12px; color: var(--text-sub)">{{ row.sectionTitle }}</div>
                </template>
              </el-table-column>
              <el-table-column prop="taskTitle" label="学习任务标题" min-width="240">
                <template #default="{ row }">
                  <span>{{ displayTaskTitle(row) }}</span>
                  <el-tag v-if="row.isDemoLesson" size="small" type="danger" style="margin-left: 6px">演示课时 ≥30分钟</el-tag>
                </template>
              </el-table-column>
              <el-table-column label="类型" width="130">
                <template #default="{ row }">
                  <el-tag size="small">{{ taskTypeLabel(row.taskType) }} · {{ row.resolution }}</el-tag>
                </template>
              </el-table-column>
              <el-table-column label="状态 / 直播提示" width="150">
                <template #default="{ row }">
                  <el-tag v-if="row.taskType === 'live'" type="warning" effect="dark" size="small">
                    直播状态：{{ row.liveStatus || '未开始' }}
                  </el-tag>
                  <el-tag v-else :type="isTaskCompleted(row.id) ? 'success' : 'info'" size="small">
                    {{ isTaskCompleted(row.id) ? '已完成' : '待学习' }}
                  </el-tag>
                </template>
              </el-table-column>
              <el-table-column label="操作" width="120" fixed="right">
                <template #default="{ row }">
                  <el-button
                    size="small"
                    :type="row.id === nextTaskId && !isTaskCompleted(row.id) ? 'primary' : 'info'"
                    :plain="row.id !== nextTaskId || isTaskCompleted(row.id)"
                    @click="startTask(row.id)"
                  >
                    {{ isTaskCompleted(row.id) ? '复习' : row.id === nextTaskId ? '继续学习' : '进入学习' }}
                  </el-button>
                </template>
              </el-table-column>
            </el-table>

            <div class="mobile-cards-only">
              <div v-for="row in detail.tasks" :key="row.id" class="subtle-box">
                <div class="flex-between" style="margin-bottom: 4px">
                  <el-tag size="small">{{ taskTypeLabel(row.taskType) }}</el-tag>
                  <el-tag size="small" :type="isTaskCompleted(row.id) ? 'success' : row.taskType === 'live' ? 'warning' : 'info'">
                    {{ row.taskType === 'live' ? (row.liveStatus || '未开始') : (isTaskCompleted(row.id) ? '已完成' : '待学习') }}
                  </el-tag>
                </div>
                <div style="font-weight: 700; font-size: 14px; margin-bottom: 4px">{{ displayTaskTitle(row) }}</div>
                <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">{{ row.chapterTitle }} · {{ row.sectionTitle }}</div>
                <el-button
                  size="small"
                  style="width: 100%"
                  :type="row.id === nextTaskId && !isTaskCompleted(row.id) ? 'primary' : 'info'"
                  :plain="row.id !== nextTaskId || isTaskCompleted(row.id)"
                  @click="startTask(row.id)"
                >
                  {{ isTaskCompleted(row.id) ? '复习' : row.id === nextTaskId ? '继续学习' : '进入学习' }}
                </el-button>
              </div>
            </div>
            <el-empty v-if="!detail.tasks?.length" description="暂无学习任务" />
          </el-tab-pane>

          <el-tab-pane name="discussion">
            <template #label>
              <span class="tab-label-full">讨论区 <SpecLabel spec="[讨论区]" /></span>
              <span class="tab-label-short">讨论</span>
            </template>
            <div class="subtle-box" style="margin-bottom: 16px">
              <div style="font-weight: 600; margin-bottom: 8px">发起课程讨论 / 提问</div>
              <el-row :gutter="10">
                <el-col :xs="24" :sm="6" style="margin-bottom: 8px">
                  <el-select v-model="newTopic.topicType" style="width: 100%">
                    <el-option label="话题" value="话题" />
                    <el-option label="问题" value="问题" />
                  </el-select>
                </el-col>
                <el-col :xs="24" :sm="18" style="margin-bottom: 8px">
                  <el-input v-model="newTopic.title" placeholder="请输入讨论标题" />
                </el-col>
              </el-row>
              <el-input v-model="newTopic.content" type="textarea" :rows="2" placeholder="输入讨论详细内容..." style="margin-bottom: 8px" />
              <el-button type="primary" size="small" @click="postDiscussion">发布到讨论区</el-button>
            </div>

            <div v-for="d in detail.discussions" :key="d.id" class="list-row">
              <div class="flex-between">
                <div>
                  <el-tag size="small" style="margin-right: 6px">{{ d.topicType }}</el-tag>
                  <strong>{{ d.title }}</strong>
                </div>
                <span style="font-size: 12px; color: var(--text-sub)">{{ d.authorName }} · {{ d.replyCount }} 回复</span>
              </div>
              <div style="font-size: 13px; color: var(--text-sub); margin-top: 6px">{{ d.content }}</div>
            </div>
            <el-empty v-if="detail.discussions.length === 0" description="暂无讨论内容" />
          </el-tab-pane>

          <el-tab-pane name="resources">
            <template #label>
              <span class="tab-label-full">资料与工程包 <SpecLabel spec="[资料区]" /></span>
              <span class="tab-label-short">资料</span>
            </template>
            <el-table :data="detail.resources" stripe class="desktop-table-only">
              <el-table-column prop="packCode" label="编号" width="130" />
              <el-table-column prop="title" label="资源名称" min-width="240" />
              <el-table-column prop="softwareVersion" label="适配软件" width="180" />
              <el-table-column prop="fileFormat" label="工程格式" width="110" />
              <el-table-column label="验收状态" width="110">
                <template #default="{ row }">
                  <el-tag size="small" :type="acceptanceTagType(row.acceptanceStatus)">{{ row.acceptanceStatus || '待验收' }}</el-tag>
                </template>
              </el-table-column>
              <el-table-column label="大小" width="100">
                <template #default="{ row }">{{ Math.max(1, Math.round(row.fileSizeBytes / 1024)) }} KB</template>
              </el-table-column>
              <el-table-column label="操作" width="120" fixed="right">
                <template #default="{ row }">
                  <el-button type="primary" size="small" plain @click="downloadFile(row.id)">下载资料</el-button>
                </template>
              </el-table-column>
            </el-table>
            <div class="mobile-cards-only">
              <div v-for="row in detail.resources" :key="row.id" class="subtle-box">
                <div style="font-weight: 700; font-size: 14px; margin-bottom: 4px">{{ row.title }}</div>
                <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">
                  {{ row.packCode }} · {{ row.softwareVersion }} · {{ Math.max(1, Math.round(row.fileSizeBytes / 1024)) }} KB
                  · {{ row.acceptanceStatus || '待验收' }}
                </div>
                <el-button type="primary" size="small" plain style="width: 100%" @click="downloadFile(row.id)">下载资料</el-button>
              </div>
            </div>
            <el-empty v-if="!detail.resources?.length" description="暂无课程资料" />
          </el-tab-pane>

          <el-tab-pane name="activities">
            <template #label>
              <span class="tab-label-full">学生动态 <SpecLabel spec="[学生动态]" /></span>
              <span class="tab-label-short">动态</span>
            </template>
            <div v-for="act in detail.activities" :key="act.id" class="list-row flex-between">
              <div>
                <el-tag size="small" style="margin-right: 8px">{{ activityTypeLabel(act.actionType) }}</el-tag>
                <span>{{ act.description }}</span>
              </div>
              <span style="font-size: 12px; color: var(--text-sub)">{{ new Date(act.createdAt).toLocaleString() }}</span>
            </div>
            <el-empty v-if="!detail.activities?.length" description="暂无学生动态" />
          </el-tab-pane>

          <el-tab-pane name="notes">
            <template #label>
              <span class="tab-label-full">学友分享笔记区</span>
              <span class="tab-label-short">笔记</span>
            </template>
            <div v-for="n in detail.sharedNotes" :key="n.id" class="list-row">
              <div class="flex-between">
                <strong>{{ n.authorName }} 分享的上课笔记</strong>
                <span style="font-size: 12px; color: var(--text-sub)">{{ new Date(n.updatedAt).toLocaleString() }}</span>
              </div>
              <div style="font-size: 13px; color: var(--text-main); margin-top: 6px">{{ noteContent(n) }}</div>
            </div>
            <el-empty v-if="detail.sharedNotes.length === 0" description="暂无学友分享的笔记" />
          </el-tab-pane>
        </el-tabs>
      </div>
    </template>
  </div>
</template>

<style scoped>
.course-header-grid {
  display: flex;
  gap: 20px;
  align-items: flex-start;
  flex-wrap: wrap;
}
.detail-cover {
  width: 280px;
  max-width: 100%;
  border-radius: 10px;
  object-fit: cover;
}
.qr-box {
  text-align: center;
  padding: 10px;
  border: 1px solid var(--border-color);
  border-radius: 10px;
  background: var(--bg-subtle);
}
.list-row {
  padding: 12px 0;
  border-bottom: 1px dashed var(--border-color);
}
.tab-label-short {
  display: none;
}
@media (max-width: 768px) {
  .tab-label-full {
    display: none;
  }
  .tab-label-short {
    display: inline;
  }
  .qr-box {
    display: none;
  }
}
</style>
