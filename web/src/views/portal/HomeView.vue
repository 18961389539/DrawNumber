<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import http from '../../api/http'
import SpecLabel from '../../components/SpecLabel.vue'
import { activityTypeLabel, submissionTypeLabel } from '../../utils/labels'
import { useAuthStore } from '../../stores/auth'

const router = useRouter()
const auth = useAuthStore()
const isStaff = computed(() => auth.isTeacherOrAdmin)
const loading = ref(true)
const summary = ref<{ courseCount: number; resourcePackCount: number; studentCount: number; totalHours: number } | null>(null)
const courses = ref<any[]>([])
const notices = ref<any[]>([])
const activities = ref<any[]>([])
const recentWorks = ref<any[]>([])
const searchKeyword = ref('')

onMounted(async () => {
  try {
    const { data } = await http.get('/portal/home')
    summary.value = data.summary
    courses.value = data.courses
    notices.value = data.notices
    activities.value = data.activities
    recentWorks.value = data.recentWorks || []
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

function scrollToCourses() {
  document.getElementById('course-catalog')?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}
</script>

<template>
  <div class="page-container">
    <section class="hero-banner">
      <div class="hero-left">
        <div class="hero-eyebrow">数字绘画实训 · 在线课程平台</div>
        <h1>数字绘画在线课程及实训平台</h1>
        <p>
          从 AIGC、StableDiffusion、ZBrush 到角色/场景绘画与 PBR 次世代角色管线，
          选一门课程即可开始学习，课件、工程包、考试与作品反馈按课程归档。
        </p>
        <div class="hero-actions">
          <el-button type="primary" size="large" @click="scrollToCourses">浏览课程</el-button>
          <el-button size="large" plain @click="router.push('/student')">进入学习中心</el-button>
          <el-button v-if="isStaff" size="large" text @click="router.push('/compliance')">平台规格与验收台账 →</el-button>
        </div>
      </div>
      <div class="hero-search">
        <div class="hero-search-title">今天想学什么？</div>
        <el-input
          v-model="searchKeyword"
          size="large"
          placeholder="搜索课程名称 / 编号 / 分类"
          clearable
          @keyup.enter="scrollToCourses"
        />
        <div class="hero-search-hint">共 {{ summary?.courseCount ?? '—' }} 门课程 · 支持按方向快速筛选</div>
      </div>
    </section>

    <div id="course-catalog" class="section-card">
      <div class="flex-between" style="margin-bottom: 16px">
        <div>
          <h2 style="margin: 0">课程目录 <SpecLabel spec="[课程列表]" /></h2>
          <div style="font-size: 13px; color: var(--text-sub); margin-top: 4px">
            先选方向，再进入课程；规格与验收口径集中放在页面底部
          </div>
        </div>
        <span v-if="searchKeyword" class="course-filter-note">
          筛选：{{ searchKeyword }}
          <el-button link type="primary" size="small" @click="searchKeyword = ''">清空</el-button>
        </span>
      </div>

      <el-row v-if="loading" :gutter="16">
        <el-col v-for="n in 6" :key="n" :xs="24" :sm="12" :md="8" style="margin-bottom: 16px">
          <el-skeleton animated :rows="4" />
        </el-col>
      </el-row>

      <el-row v-else-if="filteredCourses().length > 0" :gutter="16">
        <el-col v-for="c in filteredCourses()" :key="c.id" :xs="24" :sm="12" :md="8" style="margin-bottom: 16px">
          <el-card shadow="hover" :body-style="{ padding: '0px' }" class="course-card">
            <img
              :src="c.coverUrl"
              :alt="c.title"
              class="course-cover"
              loading="lazy"
              decoding="async"
              @click="router.push(`/courses/${c.id}`)"
            />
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
                <el-button v-if="isStaff" size="small" @click="router.push(`/mobile/course/${c.id}`)">手机端预览</el-button>
              </div>
            </div>
          </el-card>
        </el-col>
      </el-row>

      <el-empty v-else description="未找到匹配的实训课程">
        <el-button type="primary" plain @click="searchKeyword = ''">清空搜索条件</el-button>
      </el-empty>
    </div>

    <div class="section-card">
      <div class="flex-between" style="margin-bottom: 14px">
        <div>
          <h2 style="margin: 0">课程作品预览 <SpecLabel spec="[作品预览]" /></h2>
          <div style="font-size: 13px; color: var(--text-sub); margin-top: 4px">
            来自实训任务的课堂作品，展示真实创作与教师批注成果
          </div>
        </div>
        <el-button v-if="isStaff" text size="small" @click="router.push('/teacher')">进入作品批改</el-button>
      </div>
      <el-skeleton v-if="loading" :rows="4" animated />
      <div v-else-if="recentWorks.length" class="work-preview-grid">
        <div v-for="w in recentWorks" :key="w.id" class="work-preview-card">
          <el-image
            :src="w.previewImageUrl"
            :preview-src-list="[w.previewImageUrl]"
            preview-teleported
            lazy
            fit="cover"
            class="work-preview-img"
          />
          <div class="work-preview-body">
            <div class="work-preview-title">{{ w.title }}</div>
            <div class="work-preview-meta">{{ w.courseTitle }} · {{ w.studentName }}</div>
            <el-tag size="small" type="info" style="margin-top: 6px">{{ submissionTypeLabel(w.submissionType) }}</el-tag>
          </div>
        </div>
      </div>
      <el-empty v-else description="暂无公开作品预览" :image-size="64" />
    </div>

    <el-row :gutter="16" style="margin-bottom: 18px">
      <el-col :xs="24" :md="14">
        <div class="section-card" style="height: 100%">
          <div class="flex-between" style="margin-bottom: 10px">
            <h3 style="margin: 0">平台公告与实训通知 <SpecLabel spec="[公告]" /></h3>
            <el-tag size="small" type="info">实时同步</el-tag>
          </div>
          <el-skeleton v-if="loading" :rows="4" animated />
          <el-timeline v-else-if="notices.length">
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
          <el-empty v-else description="暂无公告" :image-size="56" />
        </div>
      </el-col>
      <el-col :xs="24" :md="10">
        <div class="section-card" style="height: 100%">
          <div class="flex-between" style="margin-bottom: 10px">
            <h3 style="margin: 0">学生最新实训轨迹 <SpecLabel spec="[学生动态]" /></h3>
            <el-button text size="small" @click="router.push('/archive')">查看职业档案</el-button>
          </div>
          <el-skeleton v-if="loading" :rows="4" animated />
          <template v-else-if="activities.length">
            <div v-for="act in activities.slice(0, 5)" :key="act.id" class="activity-row">
              <el-tag size="small" effect="plain">{{ activityTypeLabel(act.actionType) }}</el-tag>
              <span class="act-text">{{ act.description }}</span>
            </div>
          </template>
          <el-empty v-else description="暂无学生动态" :image-size="56" />
        </div>
      </el-col>
    </el-row>

    <div class="section-card">
      <div class="flex-between" style="margin-bottom: 14px">
        <div>
          <h2 style="margin: 0">平台规格与验收 <SpecLabel spec="[平台规格]" /></h2>
          <div style="font-size: 13px; color: var(--text-sub); margin-top: 4px">
            课程规模、资源数量、分辨率与硬件适配口径集中在此查看
          </div>
        </div>
        <el-button v-if="isStaff" size="small" plain @click="router.push('/compliance')">打开验收台账</el-button>
      </div>
      <div class="spec-grid">
        <div class="spec-box">
          <div class="spec-num">{{ summary ? `${summary.courseCount} 门` : '—' }}</div>
          <div class="spec-label">配套线上视频课程</div>
        </div>
        <div class="spec-box">
          <div class="spec-num">{{ summary ? `${summary.resourcePackCount} 套` : '—' }}</div>
          <div class="spec-label">实训资源工程文件</div>
        </div>
        <div class="spec-box">
          <div class="spec-num">{{ summary ? `${summary.totalHours}+ h` : '—' }}</div>
          <div class="spec-label">总实训课程学时</div>
        </div>
        <div class="spec-box">
          <div class="spec-num">8,192 级</div>
          <div class="spec-label">数位板压感 / ±60° 侧锋</div>
        </div>
      </div>
      <div class="spec-note">
        全部课程分辨率 ≥1080P；每门课程配备 ≥4 套可下载工程文件；《PBR次世代角色课程》含不少于 2 课时（≥30 分钟/课时）实操演示；硬件适配 XP-Pen Deco Pro MW Gen2。
      </div>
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
.hero-eyebrow {
  font-size: 12px;
  font-weight: 700;
  letter-spacing: 0.12em;
  color: #93c5fd;
  margin-bottom: 8px;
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
.hero-search {
  background: rgba(255, 255, 255, 0.1);
  border: 1px solid rgba(255, 255, 255, 0.2);
  border-radius: 14px;
  padding: 18px;
}
.hero-search-title {
  font-size: 16px;
  font-weight: 700;
  margin-bottom: 10px;
}
.hero-search-hint {
  font-size: 12px;
  color: #cbd5e1;
  margin-top: 8px;
}
.course-filter-note {
  font-size: 12px;
  color: var(--text-sub);
  display: inline-flex;
  align-items: center;
  gap: 4px;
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
.work-preview-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(190px, 1fr));
  gap: 14px;
}
.work-preview-card {
  border: 1px solid var(--border-color);
  border-radius: 10px;
  overflow: hidden;
  background: var(--bg-subtle);
}
.work-preview-img {
  width: 100%;
  height: 160px;
  display: block;
  background: var(--bg-card);
}
.work-preview-body {
  padding: 10px 12px;
}
.work-preview-title {
  font-size: 14px;
  font-weight: 700;
  line-height: 1.45;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}
.work-preview-meta {
  font-size: 12px;
  color: var(--text-sub);
  margin-top: 4px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.spec-grid {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 12px;
}
.spec-box {
  text-align: center;
  padding: 14px;
  border: 1px solid var(--border-color);
  border-radius: 10px;
  background: var(--bg-subtle);
}
.spec-num {
  font-size: 22px;
  font-weight: 700;
  color: var(--brand);
}
.spec-label {
  font-size: 12px;
  color: var(--text-sub);
  margin-top: 4px;
}
.spec-note {
  margin-top: 12px;
  font-size: 12px;
  line-height: 1.6;
  color: var(--text-sub);
}
@media (max-width: 900px) {
  .hero-banner {
    grid-template-columns: 1fr;
    padding: 18px;
  }
}
@media (max-width: 768px) {
  .spec-grid {
    grid-template-columns: 1fr 1fr;
  }
  .work-preview-grid {
    grid-template-columns: 1fr;
  }
}
</style>
