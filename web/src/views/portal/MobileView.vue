<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import SpecLabel from '../../components/SpecLabel.vue'
import { downloadCourseFile } from '../../utils/download'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()

const courses = ref<any[]>([])
const activeCourse = ref<any>(null)
const tasks = ref<any[]>([])
const resources = ref<any[]>([])
const membership = ref<any>(null)
const detailTab = ref<'catalog' | 'resources'>('catalog')
const keyword = ref('')
const catFilter = ref('all')

async function loadCourseIfNeeded() {
  const cid = route.params.id
  if (!cid) {
    activeCourse.value = null
    tasks.value = []
    resources.value = []
    membership.value = null
    return
  }
  const res = await http.get(`/courses/${cid}`)
  activeCourse.value = res.data.course
  tasks.value = res.data.tasks
  resources.value = res.data.resources
  membership.value = res.data.myMembership
  detailTab.value = 'catalog'
}

onMounted(async () => {
  const { data } = await http.get('/portal/home')
  courses.value = data.courses
  await loadCourseIfNeeded()
})

watch(() => route.params.id, loadCourseIfNeeded)

async function enrollMobile() {
  if (!auth.isLoggedIn) return router.push({ path: '/auth', query: { redirect: route.fullPath } })
  await http.post(`/courses/${activeCourse.value.id}/enroll`)
  ElMessage.success('已加入课程学习')
  await loadCourseIfNeeded()
}

async function toggleFavMobile() {
  if (!auth.isLoggedIn) return router.push({ path: '/auth', query: { redirect: route.fullPath } })
  const { data } = await http.post(`/courses/${activeCourse.value.id}/favorite`)
  ElMessage.success(data.isFavorite ? '已收藏该课程' : '已取消收藏')
  await loadCourseIfNeeded()
}

function downloadResource(fileId: number) {
  if (!auth.isLoggedIn) {
    router.push({ path: '/auth', query: { redirect: route.fullPath } })
    return
  }
  downloadCourseFile(fileId)
}

const filteredMobileCourses = computed(() => {
  return courses.value.filter((c) => {
    const kw = keyword.value.trim().toLowerCase()
    const matchKw = !kw || c.title.toLowerCase().includes(kw) || c.category.toLowerCase().includes(kw)
    const isAi = c.title.includes('AI') || c.title.includes('StableDiffusion')
    const matchCat =
      catFilter.value === 'all' || (catFilter.value === 'ai' && isAi) || (catFilter.value === 'art' && !isAi)
    return matchKw && matchCat
  })
})
</script>

<template>
  <div class="page-container">
    <div class="preview-banner section-card">
      <el-tag size="small" type="warning">手机布局预览</el-tag>
      <div style="font-size: 13px; color: var(--text-sub); margin-top: 6px">
        以下为窄屏学习布局预览，方便在电脑上查看手机效果。实际手机或平板请直接使用顶部或底部导航进入学习中心，无需套用预览框。
      </div>
    </div>

    <div class="mobile-header section-card">
      <div class="flex-between">
        <div>
          <h2 style="margin: 0 0 4px">移动学习中心 <SpecLabel spec="[手机端]" /></h2>
          <div style="font-size: 13px; color: var(--text-sub)">随时随地观看 1080P 教学视频、扫码直达课程与查看成绩反馈</div>
        </div>
        <div style="display: flex; gap: 8px">
          <el-button v-if="!auth.isLoggedIn" type="primary" size="small" @click="router.push('/auth')">手机端登录</el-button>
          <el-button v-else type="primary" size="small" @click="router.push('/student')">我的学习</el-button>
        </div>
      </div>
    </div>

    <div class="mobile-preview-frame">
      <div v-if="activeCourse" class="section-card">
        <el-button text @click="router.push('/mobile')">← 返回移动端课程列表</el-button>
        <div style="display: flex; gap: 14px; align-items: center; margin-top: 8px; flex-wrap: wrap">
          <img v-if="activeCourse.qrCodeDataUri" :src="activeCourse.qrCodeDataUri" style="width: 96px; height: 96px; border: 1px solid var(--border-color); border-radius: 8px; background: #fff; padding: 4px" />
          <div style="flex: 1; min-width: 190px">
            <el-tag size="small">{{ activeCourse.category }}</el-tag>
            <h3 style="margin: 6px 0">{{ activeCourse.title }}</h3>
            <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">教学计划：{{ activeCourse.teachingPlanName }}</div>
            <div style="display: flex; gap: 8px; flex-wrap: wrap">
              <el-button v-if="!membership?.isEnrolled" size="small" type="success" @click="enrollMobile">加入课程</el-button>
              <el-tag v-else size="small" type="success">已加入 · 进度 {{ Math.round(membership.progressPercent || 0) }}%</el-tag>
              <el-button size="small" plain :type="membership?.isFavorite ? 'warning' : 'default'" @click="toggleFavMobile">
                {{ membership?.isFavorite ? '★ 已收藏' : '☆ 收藏课程' }}
              </el-button>
            </div>
          </div>
        </div>
        <el-divider />
        <el-radio-group v-model="detailTab" size="small" style="margin-bottom: 12px">
          <el-radio-button value="catalog">课程目录 ({{ tasks.length }})</el-radio-button>
          <el-radio-button value="resources">配套工程包 ({{ resources.length }})</el-radio-button>
        </el-radio-group>

        <div v-if="detailTab === 'catalog'">
          <div v-for="t in tasks" :key="t.id" class="mobile-task-item" @click="router.push(`/study/${t.id}`)">
            <div style="flex: 1; min-width: 0">
              <div style="font-weight: 600; font-size: 14px">{{ t.taskTitle }}</div>
              <div style="font-size: 12px; color: var(--text-sub)">
                {{ t.chapterTitle }} · {{ Math.round(t.durationSeconds / 60) }} 分钟
                <el-tag v-if="t.taskType === 'live'" size="small" type="warning" style="margin-left: 4px">{{ t.liveStatus || '未开始' }}</el-tag>
              </div>
            </div>
            <el-button type="primary" size="small" plain>学习</el-button>
          </div>
        </div>

        <div v-else>
          <div v-for="r in resources" :key="r.id" class="mobile-task-item" @click="downloadResource(r.id)">
            <div style="flex: 1; min-width: 0">
              <div style="font-weight: 600; font-size: 13px">{{ r.title }}</div>
              <div style="font-size: 12px; color: var(--text-sub)">
                {{ r.packCode }} · {{ r.softwareVersion }} · {{ Math.max(1, Math.round(r.fileSizeBytes / 1024)) }} KB
              </div>
            </div>
            <el-button type="primary" size="small" plain>下载</el-button>
          </div>
          <el-empty v-if="resources.length === 0" description="暂无工程资料" />
        </div>
      </div>

      <div v-else class="section-card">
        <div class="sticky-filter">
          <el-input v-model="keyword" placeholder="搜索课程名称或方向..." clearable size="small" style="margin-bottom: 8px" />
          <el-radio-group v-model="catFilter" size="small">
            <el-radio-button value="all">全部 ({{ courses.length }})</el-radio-button>
            <el-radio-button value="ai">AIGC / AI 绘画</el-radio-button>
            <el-radio-button value="art">数字绘画与 3D</el-radio-button>
          </el-radio-group>
        </div>
        <div class="mobile-course-list">
          <div v-for="c in filteredMobileCourses" :key="c.id" class="mobile-course-card" @click="router.push(`/mobile/course/${c.id}`)">
            <img :src="c.coverUrl" class="mc-cover" />
            <div style="flex: 1">
              <div style="font-weight: 700; font-size: 15px">{{ c.title }}</div>
              <div style="font-size: 12px; color: var(--text-sub); margin: 4px 0">{{ c.teachingPlanName }} · ≥{{ c.requiredHours }}h</div>
              <el-tag size="small" type="info">{{ c.projectPackCount }} 套工程包</el-tag>
            </div>
          </div>
          <el-empty v-if="filteredMobileCourses.length === 0" description="未找到匹配课程">
            <el-button size="small" type="primary" plain @click="keyword = ''; catFilter = 'all'">重置筛选</el-button>
          </el-empty>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.preview-banner {
  display: none;
}
.mobile-preview-frame {
  max-width: none;
  margin: 0;
}
@media (min-width: 769px) {
  .preview-banner {
    display: block;
    max-width: 520px;
    margin: 0 auto 12px;
  }
  .mobile-header {
    max-width: 520px;
    margin: 0 auto 12px;
  }
  .mobile-preview-frame {
    max-width: 520px;
    margin: 0 auto;
    border: 1px solid var(--border-color);
    border-radius: 24px;
    padding: 12px;
    background: var(--bg-subtle);
    box-shadow: 0 8px 24px rgba(15, 23, 42, 0.08);
  }
}
.sticky-filter {
  position: sticky;
  top: 58px;
  z-index: 10;
  background: var(--bg-card);
  padding-bottom: 10px;
  margin-bottom: 10px;
  border-bottom: 1px solid var(--border-color);
}
.mobile-course-list {
  display: flex;
  flex-direction: column;
  gap: 12px;
}
.mobile-course-card {
  display: flex;
  gap: 12px;
  padding: 10px;
  border: 1px solid var(--border-color);
  border-radius: 10px;
  cursor: pointer;
  align-items: center;
}
.mobile-course-card:hover {
  border-color: var(--brand);
  background: var(--bg-subtle);
}
.mc-cover {
  width: 112px;
  height: 68px;
  object-fit: cover;
  border-radius: 6px;
}
.mobile-task-item {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 10px;
  padding: 10px 0;
  border-bottom: 1px dashed var(--border-color);
  cursor: pointer;
}
</style>
