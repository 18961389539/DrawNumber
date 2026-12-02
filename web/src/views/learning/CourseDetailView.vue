<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import { useUiStore } from '../../stores/ui'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const ui = useUiStore()

const loading = ref(true)
const activeTab = ref('catalog')
const detail = ref<any>(null)
const newTopic = ref({ title: '', content: '', topicType: '话题' })

const courseId = computed(() => Number(route.params.id))

async function loadDetail() {
  loading.value = true
  try {
    const { data } = await http.get(`/courses/${courseId.value}`)
    detail.value = data
  } finally {
    loading.value = false
  }
}

onMounted(loadDetail)

async function enrollCourse() {
  if (!auth.isLoggedIn) return router.push('/auth')
  await http.post(`/courses/${courseId.value}/enroll`)
  ElMessage.success('已加入课程学习')
  await loadDetail()
}

async function toggleFavorite() {
  if (!auth.isLoggedIn) return router.push('/auth')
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

function downloadFile(fileId: number) {
  window.open(`/api/courses/files/${fileId}/download`, '_blank')
}

async function postDiscussion() {
  if (!auth.isLoggedIn) return router.push('/auth')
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
    <template v-if="detail">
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
          <img :src="detail.course.coverUrl" class="detail-cover" />
          <div style="flex: 1; min-width: 240px">
            <div style="display: flex; gap: 8px; flex-wrap: wrap; margin-bottom: 8px">
              <el-tag v-if="ui.specBadgeMode" type="primary">[课程基本信息]</el-tag>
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
              <el-button type="primary" @click="detail.tasks[0] && startTask(detail.tasks[0].id)">
                {{ detail.myMembership ? `继续学习（进度 ${detail.myMembership.ProgressPercent || detail.myMembership.progressPercent || 0}%）` : '开始学习' }}
              </el-button>
              <el-button v-if="!detail.myMembership" plain type="success" @click="enrollCourse">加入课程</el-button>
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
          <el-tab-pane :label="ui.specBadgeMode ? '[课程目录]' : '课程目录'" name="catalog">
            <el-table :data="detail.tasks" stripe>
              <el-table-column prop="chapterTitle" label="章 / 节" min-width="200">
                <template #default="{ row }">
                  <div><strong>{{ row.chapterTitle }}</strong></div>
                  <div style="font-size: 12px; color: var(--text-sub)">{{ row.sectionTitle }}</div>
                </template>
              </el-table-column>
              <el-table-column prop="taskTitle" label="学习任务标题" min-width="240">
                <template #default="{ row }">
                  <span>{{ row.taskTitle }}</span>
                  <el-tag v-if="row.isDemoLesson" size="small" type="danger" style="margin-left: 6px">演示课时 ≥30分钟</el-tag>
                </template>
              </el-table-column>
              <el-table-column label="类型" width="110">
                <template #default="{ row }">
                  <el-tag size="small">{{ row.taskType }} · {{ row.resolution }}</el-tag>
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
                  <el-button type="primary" size="small" @click="startTask(row.id)">进入学习</el-button>
                </template>
              </el-table-column>
            </el-table>
          </el-tab-pane>

          <el-tab-pane :label="ui.specBadgeMode ? '[讨论区]' : '讨论区'" name="discussion">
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

          <el-tab-pane :label="ui.specBadgeMode ? '[资料区]（配套工程包下载）' : '资料与工程包'" name="resources">
            <el-table :data="detail.resources" stripe>
              <el-table-column prop="packCode" label="编号" width="130" />
              <el-table-column prop="title" label="资源名称" min-width="240" />
              <el-table-column prop="softwareVersion" label="适配软件" width="180" />
              <el-table-column prop="fileFormat" label="工程格式" width="110" />
              <el-table-column label="大小" width="100">
                <template #default="{ row }">{{ Math.max(1, Math.round(row.fileSizeBytes / 1024)) }} KB</template>
              </el-table-column>
              <el-table-column label="操作" width="120" fixed="right">
                <template #default="{ row }">
                  <el-button type="primary" size="small" plain @click="downloadFile(row.id)">下载资料</el-button>
                </template>
              </el-table-column>
            </el-table>
          </el-tab-pane>

          <el-tab-pane :label="ui.specBadgeMode ? '[学生动态]' : '学生动态'" name="activities">
            <div v-for="act in detail.activities" :key="act.id" class="list-row flex-between">
              <div>
                <el-tag size="small" style="margin-right: 8px">{{ act.actionType }}</el-tag>
                <span>{{ act.description }}</span>
              </div>
              <span style="font-size: 12px; color: var(--text-sub)">{{ new Date(act.createdAt).toLocaleString() }}</span>
            </div>
          </el-tab-pane>

          <el-tab-pane label="学友分享笔记区" name="notes">
            <div v-for="n in detail.sharedNotes" :key="n.id" class="list-row">
              <div class="flex-between">
                <strong>{{ n.authorName }} 分享的上课笔记</strong>
                <span style="font-size: 12px; color: var(--text-sub)">{{ new Date(n.updatedAt).toLocaleString() }}</span>
              </div>
              <div style="font-size: 13px; color: var(--text-main); margin-top: 6px">{{ n.Content || n.content }}</div>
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
</style>
