<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { onBeforeRouteLeave, useRoute, useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import { useUiStore } from '../../stores/ui'
import { questionTypeLabel } from '../../utils/labels'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const ui = useUiStore()

const examId = computed(() => Number(route.params.examId))
const loading = ref(true)
const loadError = ref('')
const submitting = ref(false)
const starting = ref(false)
const paper = ref<any>(null)
const examAnswers = ref<Record<string, string>>({})
const multiAnswers = ref<Record<string, string[]>>({})
const remainSec = ref(0)
let timer: number | null = null
let deadlineTs: number | null = null
let allowLeave = false
let persistReady = false

const notStarted = computed(() => Boolean(paper.value?.notStarted))
const expired = computed(() => Boolean(paper.value?.expired))
const isSubmitted = computed(() => {
  const s = paper.value?.record?.status
  return s === 'graded' || s === 'ungraded'
})
const canSubmit = computed(() => !notStarted.value && !expired.value && !isSubmitted.value && !submitting.value)
const canStart = computed(() => notStarted.value && Boolean(paper.value?.canStart))

const durationMinutes = computed(() => Number(paper.value?.exam?.durationMinutes || paper.value?.exam?.DurationMinutes || 45))

function formatRemain(sec: number) {
  const s = Math.max(0, Math.floor(sec))
  const h = Math.floor(s / 3600)
  const m = Math.floor((s % 3600) / 60)
  const r = s % 60
  if (h > 0) return `${h}:${String(m).padStart(2, '0')}:${String(r).padStart(2, '0')}`
  return `${String(m).padStart(2, '0')}:${String(r).padStart(2, '0')}`
}

function answersKey() {
  return `dp_exam_answers_${auth.user?.id || 'anon'}_${examId.value}`
}

function persistAnswers() {
  if (!persistReady || isSubmitted.value) return
  sessionStorage.setItem(
    answersKey(),
    JSON.stringify({ examAnswers: examAnswers.value, multiAnswers: multiAnswers.value }),
  )
}

function restoreDraft() {
  if (isSubmitted.value) {
    sessionStorage.removeItem(answersKey())
    return
  }
  const raw = sessionStorage.getItem(answersKey())
  if (!raw) return
  try {
    const draft = JSON.parse(raw)
    examAnswers.value = { ...examAnswers.value, ...(draft.examAnswers || {}) }
    multiAnswers.value = { ...multiAnswers.value, ...(draft.multiAnswers || {}) }
  } catch {
    sessionStorage.removeItem(answersKey())
  }
}

function unansweredCount() {
  const qs = paper.value?.questions || []
  let n = 0
  for (const q of qs) {
    const id = String(q.id)
    if (q.questionType === 'multiple') {
      if (!(multiAnswers.value[id] || []).length) n++
    } else if (!String(examAnswers.value[id] || '').trim()) {
      n++
    }
  }
  return n
}

const answeredCount = computed(() => {
  const total = paper.value?.questions?.length || 0
  return Math.max(0, total - unansweredCount())
})
const answerProgress = computed(() => {
  const total = paper.value?.questions?.length || 0
  return total ? Math.round((answeredCount.value / total) * 100) : 0
})

function isQuestionAnswered(q: any) {
  const id = String(q.id)
  if (q.questionType === 'multiple') return (multiAnswers.value[id] || []).length > 0
  return Boolean(String(examAnswers.value[id] || '').trim())
}

function scrollToQuestion(idx: number) {
  document.querySelector(`[data-q-index="${idx}"]`)?.scrollIntoView({ behavior: 'smooth', block: 'center' })
}

function clearTimer() {
  if (timer != null) {
    window.clearInterval(timer)
    timer = null
  }
}

function tick() {
  if (deadlineTs == null) return
  remainSec.value = Math.max(0, Math.floor((deadlineTs - Date.now()) / 1000))
  if (remainSec.value <= 0) {
    remainSec.value = 0
    clearTimer()
    if (canSubmit.value) {
      ElMessage.warning('考试时间已到，正在自动交卷')
      submitExam(true)
    }
  }
}

function beginCountdown() {
  clearTimer()
  if (isSubmitted.value || expired.value) return
  tick()
  timer = window.setInterval(tick, 1000)
}

async function loadPaper() {
  loading.value = true
  loadError.value = ''
  persistReady = false
  deadlineTs = null
  clearTimer()
  try {
    const { data } = await http.get(`/exams/${examId.value}/paper`)
    paper.value = data
    examAnswers.value = { ...(data.record?.answers || {}) }
    multiAnswers.value = {}
    for (const q of data.questions || []) {
      if (q.questionType === 'multiple') {
        const prev = examAnswers.value[String(q.id)] || ''
        multiAnswers.value[String(q.id)] = prev ? prev.split(',') : []
      }
    }

    if (data.notStarted) {
      remainSec.value = Number(data.remainingSeconds || 0)
      ui.setExamFocus(false)
      return
    }

    // 剩余时间以服务端返回值为准，避免本地时钟或时区导致计时偏差。
    remainSec.value = Number(data.remainingSeconds || 0)
    deadlineTs = Date.now() + remainSec.value * 1000

    restoreDraft()
    persistReady = !isSubmitted.value && !expired.value
    ui.setExamFocus(!isSubmitted.value && !expired.value)
    if (!isSubmitted.value && !expired.value) beginCountdown()
  } catch {
    loadError.value = '试卷加载失败，请稍后重试'
    paper.value = null
    ui.setExamFocus(false)
  } finally {
    loading.value = false
  }
}

async function startExam() {
  if (!canStart.value || starting.value) return
  starting.value = true
  try {
    await http.post(`/exams/${examId.value}/start`)
    await loadPaper()
  } finally {
    starting.value = false
  }
}

async function submitExam(auto = false) {
  if (!paper.value || submitting.value || isSubmitted.value) return
  for (const [qid, arr] of Object.entries(multiAnswers.value)) {
    examAnswers.value[qid] = [...arr].sort().join(',')
  }
  if (!auto) {
    const miss = unansweredCount()
    try {
      await ElMessageBox.confirm(
        miss > 0 ? `还有 ${miss} 题未作答，确定要交卷吗？交卷后不可再改。` : '确定提交答卷吗？交卷后不可再改。',
        '提交答卷',
        { type: miss > 0 ? 'warning' : 'info', confirmButtonText: '确定交卷', cancelButtonText: '继续作答' },
      )
    } catch {
      return
    }
  }
  submitting.value = true
  try {
    await http.post(`/exams/${examId.value}/submit`, { answers: examAnswers.value })
    sessionStorage.removeItem(answersKey())
    persistReady = false
    ui.setExamFocus(false)
    ElMessage.success(auto ? '已自动交卷，可在“我的考试”查看批阅状态' : '试卷已提交，可在“我的考试”查看批阅状态与成绩反馈')
  } catch {
    // 超时、重复交卷等冲突由服务端返回，刷新试卷展示最终状态
  } finally {
    submitting.value = false
  }
  await loadPaper()
}

function onBeforeUnload(e: BeforeUnloadEvent) {
  if (!isSubmitted.value && !expired.value && paper.value && !notStarted.value) {
    persistAnswers()
    e.preventDefault()
    e.returnValue = ''
  }
}

watch([examAnswers, multiAnswers], persistAnswers, { deep: true })

onBeforeRouteLeave(async (_to, _from, next) => {
  if (allowLeave || isSubmitted.value || expired.value || !paper.value || notStarted.value) {
    next()
    return
  }
  persistAnswers()
  try {
    await ElMessageBox.confirm('离开页面不会交卷，已答内容会暂存在本机。确定离开考试吗？', '离开考试', {
      type: 'warning',
      confirmButtonText: '离开',
      cancelButtonText: '继续答题',
    })
    allowLeave = true
    ui.setExamFocus(false)
    next()
  } catch {
    next(false)
  }
})

onMounted(() => {
  window.addEventListener('beforeunload', onBeforeUnload)
  loadPaper()
})
onBeforeUnmount(() => {
  clearTimer()
  persistAnswers()
  ui.setExamFocus(false)
  window.removeEventListener('beforeunload', onBeforeUnload)
})
</script>

<template>
  <div class="page-container exam-page" v-loading="loading">
    <div v-if="loadError && !paper" class="section-card">
      <el-empty :description="loadError">
        <el-button type="primary" @click="loadPaper">重新加载</el-button>
        <el-button @click="router.push('/student')">返回学习中心</el-button>
      </el-empty>
    </div>

    <template v-else-if="paper">
      <div v-if="notStarted" class="section-card exam-start">
        <el-button text size="small" @click="router.push('/student')">← 返回学习中心</el-button>
        <h2 style="margin: 8px 0">{{ paper.exam?.title || '在线考试' }}</h2>
        <div class="exam-start-meta">
          <span>限时 {{ durationMinutes }} 分钟</span>
          <span>满分 {{ paper.exam?.totalScore }} 分</span>
          <span>开考后由服务端计时，刷新或更换设备不会重置</span>
        </div>
        <el-alert
          :title="paper.message || '点击开始答题后开始计时'"
          :type="paper.canStart ? 'info' : 'warning'"
          :closable="false"
          style="margin: 16px 0"
        />
        <el-button type="primary" size="large" :disabled="!canStart" :loading="starting" @click="startExam">
          {{ canStart ? '开始答题' : '当前不可开考' }}
        </el-button>
      </div>

      <template v-else>
        <div class="flex-between section-card exam-head">
          <div>
            <el-button text size="small" @click="router.push('/student')">← 返回学习中心</el-button>
            <h2 style="margin: 4px 0 0">{{ paper.exam?.title || '在线考试' }}</h2>
            <div style="font-size: 13px; color: var(--text-sub); margin-top: 4px">
              共 {{ paper.questions?.length || 0 }} 题
              ｜ 限时 {{ durationMinutes }} 分钟
              <span v-if="paper.record?.status === 'graded'">｜ 得分 {{ paper.record.totalScore }} 分</span>
              <span v-if="paper.record?.submittedLate">｜ 迟到交卷</span>
            </div>
          </div>
          <div class="exam-timer-box">
            <template v-if="expired">
              <el-tag type="danger" size="large">考试已截止</el-tag>
            </template>
            <template v-else-if="!isSubmitted">
              <div class="timer-label">剩余时间</div>
              <div class="timer-value" :class="{ urgent: remainSec <= 300 }">{{ formatRemain(remainSec) }}</div>
            </template>
            <el-tag v-else :type="paper.record?.status === 'graded' ? 'success' : 'warning'" size="large">
              {{ paper.record?.status === 'graded' ? '已批阅' : '已交卷，待批阅' }}
            </el-tag>
          </div>
        </div>

        <el-alert
          v-if="expired"
          type="error"
          title="考试已截止，答卷无法再提交，请联系教师处理"
          :closable="false"
          style="margin-bottom: 12px"
        />

        <div v-if="(paper.questions?.length || 0) > 1" class="section-card exam-nav-card">
        <div class="exam-progress-row">
          <span>答题进度</span>
          <el-progress :percentage="answerProgress" :show-text="false" :stroke-width="6" />
          <strong>{{ answeredCount }} / {{ paper.questions.length }}</strong>
        </div>
        <div class="question-nav">
          <button
            v-for="(q, idx) in paper.questions"
            :key="q.id"
            type="button"
            class="question-nav-item"
            :class="{ answered: isQuestionAnswered(q) }"
            :aria-label="`第 ${Number(idx) + 1} 题，${isQuestionAnswered(q) ? '已答' : '未答'}`"
            @click="scrollToQuestion(Number(idx))"
          >
            {{ Number(idx) + 1 }}
          </button>
        </div>
        <div class="exam-nav-legend">
          <span><i class="nav-dot answered" />已答</span>
          <span><i class="nav-dot" />未答</span>
        </div>
      </div>

      <div class="section-card">
        <div v-for="(q, idx) in paper.questions" :key="q.id" class="question-block" :data-q-index="idx">
          <div class="q-title">{{ Number(idx) + 1 }}. ［{{ questionTypeLabel(q.questionType) }}］ {{ q.stem }}</div>

          <el-radio-group v-if="q.questionType === 'single' || q.questionType === 'judge'" v-model="examAnswers[String(q.id)]" :disabled="isSubmitted || expired">
            <el-radio v-for="opt in q.options" :key="opt" :value="opt.split('.')[0].trim()">{{ opt }}</el-radio>
          </el-radio-group>

          <el-checkbox-group v-else-if="q.questionType === 'multiple'" v-model="multiAnswers[String(q.id)]" :disabled="isSubmitted || expired">
            <el-checkbox v-for="opt in q.options" :key="opt" :value="opt.split('.')[0].trim()">{{ opt }}</el-checkbox>
          </el-checkbox-group>

          <el-input v-else-if="q.questionType === 'fill'" v-model="examAnswers[String(q.id)]" :disabled="isSubmitted || expired" placeholder="请输入填空答案" />
          <el-input v-else v-model="examAnswers[String(q.id)]" type="textarea" :rows="4" :disabled="isSubmitted || expired" placeholder="请输入简答 / 实操思路" />

          <div v-if="paper.record?.status === 'graded' && (q.correctAnswer || q.analysis)" class="answer-key">
            <span v-if="q.correctAnswer">参考答案：{{ q.correctAnswer }}</span>
            <span v-if="q.analysis"> ｜ 解析：{{ q.analysis }}</span>
          </div>
        </div>
      </div>

      <div class="section-card exam-actions">
        <el-button @click="router.push('/student')">返回学习中心</el-button>
        <el-button v-if="canSubmit" type="primary" :loading="submitting" @click="submitExam(false)">提交答卷</el-button>
      </div>
      </template>
    </template>
  </div>
</template>

<style scoped>
.exam-page {
  max-width: 1060px;
}
.exam-head {
  align-items: flex-start;
}
.exam-start {
  padding: 28px;
}
.exam-start-meta {
  display: flex;
  flex-wrap: wrap;
  gap: 16px;
  margin-top: 8px;
  font-size: 13px;
  color: var(--text-sub);
}
.exam-nav-card {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 12px;
}
.exam-progress-row {
  display: flex;
  align-items: center;
  gap: 10px;
  flex: 1 1 280px;
  font-size: 13px;
  color: var(--text-sub);
}
.exam-progress-row :deep(.el-progress) {
  flex: 1;
}
.exam-progress-row strong {
  color: var(--text-main);
  white-space: nowrap;
}
.question-nav {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}
.question-nav-item {
  width: 30px;
  height: 30px;
  border: 1px solid var(--border-color);
  border-radius: 6px;
  background: var(--bg-card);
  color: var(--text-sub);
  font-size: 12px;
  cursor: pointer;
  transition: border-color 0.2s ease, color 0.2s ease, background-color 0.2s ease;
}
.question-nav-item:hover {
  border-color: var(--brand);
  color: var(--brand);
}
.question-nav-item.answered {
  border-color: rgba(59, 130, 246, 0.35);
  background: rgba(59, 130, 246, 0.12);
  color: var(--brand);
  font-weight: 600;
}
.exam-nav-legend {
  display: flex;
  gap: 10px;
  margin-left: auto;
  font-size: 12px;
  color: var(--text-sub);
}
.nav-dot {
  display: inline-block;
  width: 8px;
  height: 8px;
  margin-right: 4px;
  border-radius: 50%;
  background: var(--border-color);
}
.nav-dot.answered {
  background: var(--brand);
}
.question-block {
  scroll-margin-top: 80px;
}
.exam-timer-box {
  text-align: right;
  min-width: 120px;
}
.timer-label {
  font-size: 12px;
  color: var(--text-sub);
}
.timer-value {
  font-size: 28px;
  font-weight: 700;
  color: var(--brand);
  font-variant-numeric: tabular-nums;
}
.timer-value.urgent {
  color: var(--el-color-danger);
}
.question-block {
  margin-bottom: 20px;
  padding-bottom: 16px;
  border-bottom: 1px solid var(--border-color);
}
.q-title {
  font-weight: 600;
  margin-bottom: 10px;
  line-height: 1.6;
}
.answer-key {
  margin-top: 8px;
  font-size: 13px;
  color: var(--surface-success-text);
}
.exam-actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
.el-radio-group,
.el-checkbox-group {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 8px;
}
@media (max-width: 768px) {
  .exam-nav-legend {
    display: none;
  }
  .exam-progress-row {
    flex-basis: 100%;
  }
}
</style>
