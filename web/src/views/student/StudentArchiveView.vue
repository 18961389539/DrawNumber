<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import echarts from '../../utils/echarts'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import { useUiStore } from '../../stores/ui'
import PageHeader from '../../components/PageHeader.vue'
import { permissionLabel, projectStatusLabel, submissionTypeLabel } from '../../utils/labels'
import WorkCompareDialog from '../../components/WorkCompareDialog.vue'
import { downloadCourseFile } from '../../utils/download'

const route = useRoute()
const auth = useAuthStore()
const ui = useUiStore()
const archiveWorksMode = ref<'gallery' | 'table'>('gallery')
const compareVisible = ref(false)
const compareWork = ref<any>(null)
function openArchiveCompare(w: any) {
  compareWork.value = w
  compareVisible.value = true
}

function downloadArchiveResource(fileId: number) {
  downloadCourseFile(fileId)
}
let radarObserver: ResizeObserver | null = null

const studentList = ref<any[]>([])
const selectedStudentId = ref<number | undefined>(route.params.userId ? Number(route.params.userId) : undefined)
const archive = ref<any>(null)
const loadError = ref('')
const radarRef = ref<HTMLElement | null>(null)
const dimensionList = computed(() => {
  const ev = archive.value?.evaluation
  if (!ev) return []
  return [
    { label: '学习过程', score: Number(ev.processScore) || 0, color: '#3b82f6' },
    { label: '任务完成度', score: Number(ev.taskCompletionScore) || 0, color: '#10b981' },
    { label: '理论考试', score: Number(ev.theoryExamScore) || 0, color: '#f59e0b' },
    { label: '实训作业', score: Number(ev.homeworkScore) || 0, color: '#8b5cf6' },
    { label: '学生考勤', score: Number(ev.attendanceScore) || 0, color: '#ec4899' },
  ]
})
const weightsDialog = ref(false)
const weightForm = ref({ process: 20, task: 20, exam: 20, homework: 30, attendance: 10 })
const weightSum = computed(() => Object.values(weightForm.value).reduce((sum, v) => sum + Number(v || 0), 0))
const weightSumValid = computed(() => Math.abs(weightSum.value - 100) < 0.01)

async function loadArchive() {
  loadError.value = ''
  try {
    if (auth.isTeacherOrAdmin && studentList.value.length === 0) {
      const sRes = await http.get('/archive/students')
      studentList.value = sRes.data
      if (!selectedStudentId.value && studentList.value.length > 0) {
        selectedStudentId.value = studentList.value[0].id
      }
    }
    if (auth.isTeacherOrAdmin && studentList.value.length === 0) {
      archive.value = null
      loadError.value = '当前账号暂无可查看的学生档案'
      return
    }
    const url = selectedStudentId.value ? `/archive/student/${selectedStudentId.value}` : '/archive/student'
    const { data } = await http.get(url)
    archive.value = data
    if (data.evaluation?.weights) {
      weightForm.value = { ...data.evaluation.weights }
    }
    await nextTick()
    renderRadar()
  } catch {
    loadError.value = '学生档案加载失败，请稍后重试'
  }
}

function renderRadar() {
  if (!radarRef.value || !archive.value) return
  if (!radarObserver) {
    radarObserver = new ResizeObserver(() => {
      if (radarRef.value) echarts.getInstanceByDom(radarRef.value)?.resize()
    })
    radarObserver.observe(radarRef.value)
  }
  const ev = archive.value.evaluation
  const chart = echarts.getInstanceByDom(radarRef.value) || echarts.init(radarRef.value)
  const labelColor = ui.darkStudio ? '#cbd5e1' : '#334155'
  const lineColor = ui.darkStudio ? '#3b4252' : '#e2e8f0'
  chart.setOption({
    radar: {
      axisName: { color: labelColor },
      splitLine: { lineStyle: { color: lineColor } },
      axisLine: { lineStyle: { color: lineColor } },
      splitArea: { areaStyle: { color: ui.darkStudio ? ['rgba(255,255,255,0.02)', 'rgba(255,255,255,0.05)'] : ['#f8fafc', '#ffffff'] } },
      indicator: [
        { name: '学习过程', max: 100 },
        { name: '任务完成度', max: 100 },
        { name: '理论考试', max: 100 },
        { name: '实训作业', max: 100 },
        { name: '学生考勤', max: 100 },
      ],
    },
    series: [
      {
        type: 'radar',
        data: [
          {
            value: [ev.processScore, ev.taskCompletionScore, ev.theoryExamScore, ev.homeworkScore, ev.attendanceScore],
            name: '五维教学评估',
            areaStyle: { color: 'rgba(59, 130, 246, 0.25)' },
            lineStyle: { color: '#3b82f6' },
          },
        ],
      },
    ],
  }, true)
}

watch(() => ui.darkStudio, () => renderRadar())

onMounted(loadArchive)
onBeforeUnmount(() => {
  radarObserver?.disconnect()
  radarObserver = null
})

async function saveWeights() {
  if (!weightSumValid.value) {
    ElMessage.warning('五项权重之和必须为 100%')
    return
  }
  await http.post('/archive/weights', weightForm.value)
  ElMessage.success('评估权重已保存，并已重算全员档案')
  weightsDialog.value = false
  await loadArchive()
}

function printReport() {
  window.print()
}
</script>

<template>
  <div class="page-container">
    <template v-if="archive">
    <PageHeader
      class="no-print"
      title="学生数字职业档案与五维教学评估系统"
      description="汇总五维评估结果、项目完成情况与实训作品档案，支持导出 PDF 报告"
      spec="[学生档案功能]"
    >
      <template #breadcrumb>
        <el-breadcrumb separator="/">
          <el-breadcrumb-item :to="{ path: '/' }">首页</el-breadcrumb-item>
          <el-breadcrumb-item :to="{ path: '/student' }">学习中心</el-breadcrumb-item>
          <el-breadcrumb-item>学生职业档案与五维评估</el-breadcrumb-item>
        </el-breadcrumb>
      </template>
      <template #actions>
        <el-select v-if="auth.isTeacherOrAdmin" v-model="selectedStudentId" placeholder="切换查看学生档案" style="width: 200px" @change="loadArchive">
          <el-option
            v-for="s in studentList"
            :key="s.id"
            :label="`${s.displayName}${s.totalScore != null ? ` (${s.totalScore}分)` : ''}`"
            :value="s.id"
          />
        </el-select>
        <el-button v-if="auth.isAdmin" size="small" @click="weightsDialog = true">调整评估权重</el-button>
        <el-button type="primary" size="small" @click="printReport">导出 / 打印 PDF 评估报告</el-button>
      </template>
    </PageHeader>

    <!-- 职业档案头部 -->
    <div class="section-card">
      <div class="flex-between">
        <div>
          <h2 style="margin: 0">{{ archive.student.displayName }} · 数字职业档案</h2>
          <div style="font-size: 13px; color: var(--text-sub); margin-top: 6px">
            院系部门：{{ archive.student.departmentName }} ｜ 邮箱：{{ archive.student.email }} ｜ 权限：{{ permissionLabel(archive.student.studentPermission) }}
            <el-tag v-if="archive.evaluation.scope === 'teacher_courses'" size="small" type="info" style="margin-left: 6px">按本人授课课程统计</el-tag>
          </div>
          <div style="font-size: 13px; color: var(--text-sub); margin-top: 4px">{{ archive.student.bio }}</div>
        </div>
        <div style="text-align: right">
          <div style="font-size: 30px; font-weight: 700; color: var(--brand)">{{ archive.evaluation.totalScore }} 分</div>
          <el-tag type="success" effect="dark">综合评级：{{ archive.evaluation.gradeLevel }}</el-tag>
        </div>
      </div>
    </div>

    <el-row :gutter="16">
      <el-col :xs="24" :md="11">
        <div class="section-card" style="height: 100%">
          <h3 style="margin-top: 0">五维学习结果评估雷达图</h3>
          <div class="radar-layout">
            <div ref="radarRef" class="radar-chart" />
            <div class="dimension-list">
              <div v-for="d in dimensionList" :key="d.label" class="dimension-row">
                <div class="dimension-head">
                  <span>{{ d.label }}</span>
                  <strong>{{ Math.round(d.score) }}</strong>
                </div>
                <el-progress :percentage="Math.round(d.score)" :show-text="false" :stroke-width="6" :color="d.color" />
              </div>
            </div>
          </div>
          <div class="info-callout">
            <strong>评估报告建议：</strong>{{ archive.evaluation.suggestion }}
          </div>
        </div>
      </el-col>
      <el-col :xs="24" :md="13">
        <div class="section-card" style="height: 100%">
          <h3 style="margin-top: 0">完成项目情况与考勤统计</h3>
          <div style="margin-bottom: 10px; font-size: 13px">
            累计学习时长：<strong>{{ archive.student.totalStudyMinutes }} 分钟</strong> ｜
            实训考勤：正常 <strong>{{ archive.attendanceSummary.presentCount }}</strong> 次，迟到 {{ archive.attendanceSummary.lateCount }} 次
          </div>
          <el-table :data="archive.projects" size="small" stripe max-height="260">
            <el-table-column prop="courseCode" label="编号" width="80" />
            <el-table-column prop="courseTitle" label="课程 / 项目名称" min-width="180" />
            <el-table-column label="完成度" width="120">
              <template #default="{ row }">{{ Math.round(row.progressPercent) }}%</template>
            </el-table-column>
            <el-table-column label="状态" width="90">
              <template #default="{ row }">{{ projectStatusLabel(row.status) }}</template>
            </el-table-column>
          </el-table>
        </div>
      </el-col>
    </el-row>

    <div class="section-card">
      <div class="flex-between" style="margin-bottom: 12px">
        <h3 style="margin: 0">实训作业与数字绘画作品档案</h3>
        <el-radio-group v-model="archiveWorksMode" size="small" class="no-print">
          <el-radio-button value="gallery">作品画廊</el-radio-button>
          <el-radio-button value="table">档案明细表</el-radio-button>
        </el-radio-group>
      </div>

      <el-row v-if="archiveWorksMode === 'gallery' && archive.worksAndHomeworks.length" :gutter="14">
        <el-col v-for="w in archive.worksAndHomeworks" :key="w.id" :xs="24" :sm="12" :md="8" style="margin-bottom: 12px">
          <div style="border: 1px solid var(--border-color); border-radius: 10px; overflow: hidden; background: var(--bg-subtle)">
            <el-image
              v-if="w.annotationImageDataUrl || w.previewImageUrl"
              :src="w.annotationImageDataUrl || w.previewImageUrl"
              :preview-src-list="[w.previewImageUrl, w.annotationImageDataUrl].filter(Boolean)"
              preview-teleported
              fit="cover"
              style="width: 100%; height: 150px; display: block"
            />
            <div v-else class="work-placeholder">
              <el-icon><Picture /></el-icon>
              <span>暂无预览图</span>
            </div>
            <div style="padding: 10px 12px">
              <div class="flex-between" style="margin-bottom: 4px">
                <el-tag size="small">{{ submissionTypeLabel(w.submissionType) }}</el-tag>
                <el-tag size="small" :type="w.score != null ? 'success' : 'warning'">{{ w.score != null ? `${w.score} 分` : '待评' }}</el-tag>
              </div>
              <div style="font-weight: 700; font-size: 13px; margin-bottom: 4px">{{ w.title }}</div>
              <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">{{ w.teacherFeedback || '暂无评语' }}</div>
              <el-button size="small" type="primary" plain class="no-print" style="width: 100%" @click="openArchiveCompare(w)">
                {{ w.annotationImageDataUrl ? '原图 / 批注大图对比' : '放大查看详情' }}
              </el-button>
            </div>
          </div>
        </el-col>
      </el-row>
      <el-empty v-else-if="archiveWorksMode === 'gallery'" description="暂无实训作品档案" :image-size="80" />

      <el-table v-else :data="archive.worksAndHomeworks" stripe>
        <el-table-column label="缩略图" width="105">
          <template #default="{ row }">
            <el-image
              v-if="row.annotationImageDataUrl || row.previewImageUrl"
              :src="row.annotationImageDataUrl || row.previewImageUrl"
              :preview-src-list="[row.previewImageUrl, row.annotationImageDataUrl].filter(Boolean)"
              preview-teleported
              fit="cover"
              style="width: 76px; height: 46px; border-radius: 6px; display: block"
            />
            <span v-else>—</span>
          </template>
        </el-table-column>
        <el-table-column prop="title" label="作品 / 作业标题" min-width="200" />
        <el-table-column label="类型" width="120">
          <template #default="{ row }">{{ submissionTypeLabel(row.submissionType) }}</template>
        </el-table-column>
        <el-table-column label="得分" width="90">
          <template #default="{ row }">{{ row.score != null ? `${row.score} 分` : '待评' }}</template>
        </el-table-column>
        <el-table-column prop="teacherFeedback" label="教师评估评语" min-width="220" />
        <el-table-column label="对比" width="110" class-name="no-print">
          <template #default="{ row }">
            <el-button size="small" type="primary" plain @click="openArchiveCompare(row)">大图对比</el-button>
          </template>
        </el-table-column>
      </el-table>
    </div>

    <WorkCompareDialog v-model="compareVisible" :work="compareWork" />

    <div class="section-card">
      <h3 style="margin-top: 0">关联课程数字资源（36套工程包节选）</h3>
      <el-table :data="archive.resources" size="small" stripe>
        <el-table-column prop="packCode" label="资源编号" width="130" />
        <el-table-column prop="title" label="工程资源名称" min-width="240" />
        <el-table-column prop="softwareVersion" label="适配软件" width="180" />
        <el-table-column prop="acceptanceStatus" label="验收状态" width="110" />
        <el-table-column label="下载" width="100">
          <template #default="{ row }">
            <el-button link type="primary" @click="downloadArchiveResource(row.id)">下载工程</el-button>
          </template>
        </el-table-column>
      </el-table>
    </div>

    <el-dialog v-model="weightsDialog" title="调整五维评估权重（%）" width="min(94vw, 420px)">
      <el-form label-width="120px">
        <el-form-item label="学习过程"><el-input-number v-model="weightForm.process" :min="0" :max="100" /></el-form-item>
        <el-form-item label="任务完成度"><el-input-number v-model="weightForm.task" :min="0" :max="100" /></el-form-item>
        <el-form-item label="理论考试分数"><el-input-number v-model="weightForm.exam" :min="0" :max="100" /></el-form-item>
        <el-form-item label="实训作业完成度"><el-input-number v-model="weightForm.homework" :min="0" :max="100" /></el-form-item>
        <el-form-item label="学生考勤"><el-input-number v-model="weightForm.attendance" :min="0" :max="100" /></el-form-item>
      </el-form>
      <div class="flex-between" style="font-size: 13px">
        <span>五项合计：<strong :style="{ color: weightSumValid ? 'var(--surface-success-text)' : '#dc2626' }">{{ weightSum }}%</strong></span>
        <span style="color: var(--text-sub)">仅管理员可修改全局权重</span>
      </div>
      <template #footer>
        <el-button @click="weightsDialog = false">取消</el-button>
        <el-button type="primary" :disabled="!weightSumValid" @click="saveWeights">保存并重算全员评估</el-button>
      </template>
    </el-dialog>
    </template>
    <div v-else-if="loadError" class="section-card">
      <el-empty :description="loadError">
        <el-button type="primary" @click="loadArchive">重新加载</el-button>
      </el-empty>
    </div>
    <div v-else class="section-card">
      <el-skeleton :rows="8" animated />
    </div>
  </div>
</template>

<style scoped>
.radar-layout {
  display: flex;
  align-items: center;
  gap: 14px;
}
.radar-chart {
  flex: 1 1 56%;
  min-width: 0;
  height: 270px;
}
.dimension-list {
  flex: 1 1 44%;
  display: flex;
  flex-direction: column;
  gap: 10px;
}
.dimension-head {
  display: flex;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 5px;
  font-size: 12px;
  color: var(--text-sub);
}
.dimension-head strong {
  color: var(--text-main);
  font-size: 13px;
}
.work-placeholder {
  height: 150px;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  font-size: 12px;
  color: var(--text-sub);
  background: linear-gradient(135deg, var(--bg-subtle), var(--bg-card));
  border-bottom: 1px solid var(--border-color);
}
.work-placeholder .el-icon {
  font-size: 26px;
  opacity: 0.7;
}
@media (max-width: 992px) {
  .radar-layout {
    flex-direction: column;
    align-items: stretch;
  }
  .radar-chart {
    flex: none;
    width: 100%;
    height: 260px;
  }
  .dimension-list {
    flex: none;
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}
@media (max-width: 520px) {
  .dimension-list {
    grid-template-columns: 1fr;
  }
}
</style>
