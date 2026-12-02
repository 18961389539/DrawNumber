<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import { useUiStore } from '../../stores/ui'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const ui = useUiStore()

const courses = ref<any[]>([])
const activeCourse = ref<any>(null)
const tasks = ref<any[]>([])
const resources = ref<any[]>([])
const keyword = ref('')
const catFilter = ref('all')

onMounted(async () => {
  const { data } = await http.get('/portal/home')
  courses.value = data.courses
  const cid = route.params.id
  if (cid) {
    const res = await http.get(`/courses/${cid}`)
    activeCourse.value = res.data.course
    tasks.value = res.data.tasks
    resources.value = res.data.resources
  }
})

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
    <div class="mobile-header section-card">
      <div class="flex-between">
        <div>
          <el-tag size="small" type="success">{{ ui.label('[手机端] 移动学习自适应入口', '移动学习自适应入口') }}</el-tag>
          <h2 style="margin: 6px 0 4px">移动学习中心（iPad / 手机 H5）</h2>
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
          <img v-if="activeCourse.qrCodeDataUri" :src="activeCourse.qrCodeDataUri" style="width: 96px; height: 96px; border: 1px solid var(--border-color); border-radius: 8px" />
          <div style="flex: 1; min-width: 200px">
            <el-tag size="small">{{ activeCourse.category }}</el-tag>
            <h3 style="margin: 6px 0">{{ activeCourse.title }}</h3>
            <div style="font-size: 12px; color: var(--text-sub)">教学计划：{{ activeCourse.teachingPlanName }}</div>
          </div>
        </div>
        <el-divider />
        <h4 style="margin: 0 0 10px">课程任务目录（点击开始移动观看）</h4>
        <div v-for="t in tasks" :key="t.id" class="mobile-task-item" @click="router.push(`/study/${t.id}`)">
          <div>
            <div style="font-weight: 600; font-size: 14px">{{ t.taskTitle }}</div>
            <div style="font-size: 12px; color: var(--text-sub)">{{ t.chapterTitle }} · {{ Math.round(t.durationSeconds / 60) }} 分钟</div>
          </div>
          <el-button type="primary" size="small" plain>学习</el-button>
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
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.mobile-preview-frame {
  max-width: 520px;
  margin: 0 auto;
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
