<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import http from '../../api/http'
import { useUiStore } from '../../stores/ui'

const ui = useUiStore()
const router = useRouter()
const loading = ref(true)
const summary = ref({ courseCount: 9, resourcePackCount: 36, studentCount: 6, totalHours: 40 })
const courses = ref<any[]>([])
const notices = ref<any[]>([])
const activities = ref<any[]>([])
const searchKeyword = ref('')

onMounted(async () => {
  try {
    const { data } = await http.get('/portal/home')
    summary.value = data.summary
    courses.value = data.courses
    notices.value = data.notices
    activities.value = data.activities
  } finally {
    loading.value = false
  }
})

const filteredCourses = () => {
  const kw = searchKeyword.value.trim().toLowerCase()
  if (!kw) return courses.value
  return courses.value.filter(
    (c) => c.title.toLowerCase().includes(kw) || c.category.toLowerCase().includes(kw) || c.code.toLowerCase().includes(kw),
  )
}
</script>

<template>
  <div class="page-container">
    <section class="hero-banner">
      <div class="hero-left">
        <div class="hero-badges">
          <el-tag type="warning" effect="dark">数字绘画实训包（6套）</el-tag>
          <el-tag type="success" effect="dark">XP-Pen Deco Pro MW Gen2 硬件适配</el-tag>
          <el-tag effect="dark">≥1080P 全高清课程</el-tag>
        </div>
        <h1>数字绘画在线课程及实训平台</h1>
        <p>
          集 <strong>AIGC 创作</strong>、<strong>StableDiffusion 工作流</strong>、<strong>ZBrush 数字雕刻</strong>、
          <strong>角色/场景绘画</strong> 与 <strong>PBR 次世代角色管线</strong> 于一体，打通多端学习、云端工程包下载、
          游戏美术/影视动画圈点批注反馈、在线考试与五维教学评估闭环。
        </p>
        <div class="hero-actions">
          <el-button type="primary" size="large" @click="router.push('/student')">{{ ui.label('进入 [学习中心]', '进入学习中心') }}</el-button>
          <el-button size="large" @click="router.push('/mobile')">{{ ui.label('打开 [手机端]', '打开手机端') }}</el-button>
          <el-button size="large" plain @click="router.push('/compliance')">数位板模拟联调与验收台账</el-button>
        </div>
      </div>
      <div class="hero-kpis">
        <div class="kpi-box">
          <div class="kpi-num">{{ summary.courseCount }} 门</div>
          <div class="kpi-label">配套线上视频课程</div>
        </div>
        <div class="kpi-box">
          <div class="kpi-num">{{ summary.resourcePackCount }} 套</div>
          <div class="kpi-label">实训资源工程文件</div>
        </div>
        <div class="kpi-box">
          <div class="kpi-num">{{ summary.totalHours }}+ h</div>
          <div class="kpi-label">总实训课程学时</div>
        </div>
        <div class="kpi-box">
          <div class="kpi-num">8,192 级</div>
          <div class="kpi-label">数位板压感 / ±60°侧锋</div>
        </div>
      </div>
    </section>

    <el-row :gutter="16" style="margin-bottom: 18px">
      <el-col :xs="24" :md="14">
        <div class="section-card" style="height: 100%">
          <div class="flex-between" style="margin-bottom: 10px">
            <h3 style="margin: 0">{{ ui.label('[公告] 平台动态与实训通知', '平台公告与实训通知') }}</h3>
            <el-tag size="small" type="info">实时同步</el-tag>
          </div>
          <el-timeline>
            <el-timeline-item
              v-for="n in notices"
              :key="n.id"
              :type="n.noticeType === 'upgrade' ? 'primary' : 'success'"
              :timestamp="new Date(n.createdAt).toLocaleDateString()"
            >
              <strong>{{ n.title }}</strong>
              <div style="font-size: 13px; color: var(--text-sub); margin-top: 4px">{{ n.content }}</div>
            </el-timeline-item>
          </el-timeline>
        </div>
      </el-col>
      <el-col :xs="24" :md="10">
        <div class="section-card" style="height: 100%">
          <div class="flex-between" style="margin-bottom: 10px">
            <h3 style="margin: 0">{{ ui.label('[学生动态] 最新实训轨迹', '学生最新实训轨迹') }}</h3>
            <el-button text size="small" @click="router.push('/archive')">查看职业档案</el-button>
          </div>
          <div v-for="act in activities.slice(0, 5)" :key="act.id" class="activity-row">
            <el-tag size="small" effect="plain">{{ act.actionType === 'join_course' ? '选课' : '学习' }}</el-tag>
            <span class="act-text">{{ act.description }}</span>
          </div>
        </div>
      </el-col>
    </el-row>

    <div class="section-card">
      <div class="flex-between" style="margin-bottom: 16px">
        <div>
          <h2 style="margin: 0">录播专区 · 9门核心实训课程及36套配套工程资源</h2>
          <div style="font-size: 13px; color: var(--text-sub); margin-top: 4px">
            全部课程分辨率 ≥ 1080P，每门课程均配备 ≥ 4 套可下载工程文件；《PBR次世代角色课程》含不少于 2 课时（≥30分钟/课时）实操演示
          </div>
        </div>
        <el-input v-model="searchKeyword" placeholder="搜索课程名称 / 编号 / 分类" clearable style="width: 260px" />
      </div>

      <el-row v-if="loading" :gutter="16">
        <el-col v-for="n in 6" :key="n" :xs="24" :sm="12" :md="8" style="margin-bottom: 16px">
          <el-skeleton animated :rows="4" />
        </el-col>
      </el-row>

      <el-row v-else-if="filteredCourses().length > 0" :gutter="16">
        <el-col v-for="c in filteredCourses()" :key="c.id" :xs="24" :sm="12" :md="8" style="margin-bottom: 16px">
          <el-card shadow="hover" :body-style="{ padding: '0px' }" class="course-card">
            <img :src="c.coverUrl" :alt="c.title" class="course-cover" @click="router.push(`/courses/${c.id}`)" />
            <div style="padding: 14px">
              <div class="flex-between" style="margin-bottom: 6px">
                <div>
                  <el-tag size="small" type="primary">{{ c.code }} · {{ c.courseType }}</el-tag>
                  <el-tag v-if="c.code === 'C-09'" size="small" type="danger" effect="dark" style="margin-left: 4px">2课时演示</el-tag>
                </div>
                <span style="font-size: 12px; color: var(--text-sub)">≥ {{ c.requiredHours }} 小时</span>
              </div>
              <div class="course-title" @click="router.push(`/courses/${c.id}`)">{{ c.title }}</div>
              <div class="course-desc" :title="c.description">{{ c.description }}</div>
              <div class="flex-between" style="margin-top: 12px; font-size: 12px; color: var(--text-sub)">
                <span>讲师：{{ c.teacherName }}</span>
                <span>工程包：{{ c.projectPackCount }} 套</span>
              </div>
              <div style="margin-top: 12px; display: flex; gap: 8px">
                <el-button type="primary" size="small" style="flex: 1" @click="router.push(`/courses/${c.id}`)">进入课程</el-button>
                <el-button size="small" @click="router.push(`/mobile/course/${c.id}`)">手机端</el-button>
              </div>
            </div>
          </el-card>
        </el-col>
      </el-row>

      <el-empty v-else description="未找到匹配的实训课程">
        <el-button type="primary" plain @click="searchKeyword = ''">清空搜索条件</el-button>
      </el-empty>
    </div>
  </div>
</template>

<style scoped>
.hero-banner {
  background: linear-gradient(135deg, #0f172a 0%, #1e3a8a 55%, #312e81 100%);
  color: #fff;
  border-radius: 16px;
  padding: 28px;
  margin-bottom: 18px;
  display: grid;
  grid-template-columns: 1.4fr 1fr;
  gap: 24px;
  align-items: center;
}
.hero-badges {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  margin-bottom: 10px;
}
.hero-left h1 {
  margin: 0 0 10px;
  font-size: 28px;
}
.hero-left p {
  margin: 0 0 18px;
  line-height: 1.65;
  color: #e2e8f0;
  font-size: 14px;
}
.hero-actions {
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
}
.hero-kpis {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 12px;
}
.kpi-box {
  background: rgba(255, 255, 255, 0.12);
  border: 1px solid rgba(255, 255, 255, 0.2);
  border-radius: 12px;
  padding: 14px;
  text-align: center;
}
.kpi-num {
  font-size: 22px;
  font-weight: 700;
}
.kpi-label {
  font-size: 12px;
  color: #cbd5e1;
  margin-top: 4px;
}
.activity-row {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 0;
  border-bottom: 1px dashed var(--border-color);
  font-size: 13px;
}
.act-text {
  color: var(--text-main);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.course-card {
  border-radius: 12px;
  overflow: hidden;
  transition: transform 0.2s ease, box-shadow 0.2s ease;
}
.course-card:hover {
  transform: translateY(-2px);
}
.course-cover {
  width: 100%;
  height: 165px;
  object-fit: cover;
  cursor: pointer;
  display: block;
}
.course-title {
  font-size: 16px;
  font-weight: 700;
  color: var(--text-main);
  cursor: pointer;
  margin-bottom: 6px;
}
.course-desc {
  font-size: 12px;
  color: var(--text-sub);
  line-height: 1.55;
  height: 38px;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  text-overflow: ellipsis;
}
@media (max-width: 900px) {
  .hero-banner {
    grid-template-columns: 1fr;
    padding: 18px;
  }
}
</style>
