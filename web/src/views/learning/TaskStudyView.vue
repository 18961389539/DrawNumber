<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import SpecLabel from '../../components/SpecLabel.vue'
import { taskTypeLabel } from '../../utils/labels'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const theaterMode = ref(false)
const loading = ref(true)
const loadError = ref('')
const playerEl = ref<HTMLElement | null>(null)

const taskId = computed(() => Number(route.params.taskId))
const data = ref<any>(null)
const sideTab = ref(typeof route.query.tab === 'string' ? route.query.tab : 'catalog')

// 正式视频播放：签名票据 + 原生 video（支持 Range、拖动与续播）。
const videoEl = ref<HTMLVideoElement | null>(null)
const mediaUrl = ref('')
const usingVideo = ref(false)
const mediaError = ref('')

// Canvas 演示播放器状态（课程尚未接入正式视频时使用）
const canvasRef = ref<HTMLCanvasElement | null>(null)
const playing = ref(false)
const currentSec = ref(0)
const playbackRate = ref(1)
let animTimer: number | null = null
let heartbeatTick = 0
let lastVideoHeartbeatSec = 0

// Q&A form
const qaForm = ref({ title: '', content: '' })
const qaAttachment = ref<File | null>(null)
const replyText = ref<Record<number, string>>({})

// Note form
const noteContent = ref('')
const shareToClassmates = ref(true)

// Homework & Appointment form
const hwForm = ref({ submissionType: 'homework', title: '', description: '' })
const hwFile = ref<File | null>(null)
const apptForm = ref({ homeworkId: 0, topicNote: '' })
const apptRange = ref<[Date, Date] | null>(null)
const apptDialogVisible = ref(false)

async function loadTask() {
  loading.value = true
  loadError.value = ''
  mediaError.value = ''
  usingVideo.value = false
  mediaUrl.value = ''
  lastVideoHeartbeatSec = 0
  // 切换课时时先清空旧内容，避免“继续下一节”按钮短暂沿用上一节状态。
  if (data.value?.task?.id !== taskId.value) data.value = null
  try {
    const res = await http.get(`/learning/task/${taskId.value}`)
    data.value = res.data
    currentSec.value = res.data.lastPositionSeconds || 0

    if (res.data.task?.mediaUrl) {
      try {
        const ticket = await http.get(`/media/tasks/${taskId.value}/ticket`)
        mediaUrl.value = ticket.data.url
        usingVideo.value = true
      } catch {
        mediaError.value = '正式视频暂不可用，当前为演示课件'
      }
    }

    await nextTick()
    if (usingVideo.value) {
      if (videoEl.value) {
        const resume = Number(res.data.lastPositionSeconds || 0)
        if (resume > 0) videoEl.value.currentTime = resume
        lastVideoHeartbeatSec = Math.floor(resume)
      }
    } else {
      drawDemoFrame()
    }
  } catch {
    loadError.value = '学习任务加载失败，请稍后重试'
    data.value = null
  } finally {
    loading.value = false
  }
}

function onKeyDown(ev: KeyboardEvent) {
  const tag = (ev.target as HTMLElement)?.tagName
  if (tag === 'INPUT' || tag === 'TEXTAREA') return
  if (ev.code === 'Space') {
    ev.preventDefault()
    togglePlay()
  } else if (ev.code === 'ArrowRight' && data.value) {
    seekBy(15)
  } else if (ev.code === 'ArrowLeft') {
    seekBy(-15)
  }
}

function seekBy(delta: number) {
  if (!data.value) return
  if (usingVideo.value && videoEl.value) {
    const duration = Number.isFinite(videoEl.value.duration) ? videoEl.value.duration : taskDuration()
    videoEl.value.currentTime = Math.max(0, Math.min(duration, videoEl.value.currentTime + delta))
    return
  }
  currentSec.value = Math.max(0, Math.min(taskDuration(), currentSec.value + delta))
  drawDemoFrame()
}


function taskDuration() {
  return data.value?.task?.durationSeconds || data.value?.task?.DurationSeconds || 1800
}

const nextTask = computed(() => {
  const tasks = data.value?.tasks || []
  const index = tasks.findIndex((t: any) => t.id === taskId.value)
  if (index >= 0) return tasks[index + 1] || null
  return tasks.find((t: any) => !t.completed) || null
})

const gradedHomework = computed(() =>
  (data.value?.myHomeworks || []).find(
    (h: any) => h.status === 'graded' && (h.teacherFeedback || h.annotationImageDataUrl),
  ),
)

const primaryMode = computed(() => {
  if (data.value?.isCompleted && nextTask.value) return 'next'
  if (gradedHomework.value) return 'feedback'
  if (data.value?.isCompleted && !nextTask.value) return 'course'
  return 'submit'
})

const primaryLabel = computed(() => {
  if (primaryMode.value === 'feedback') return '查看教师反馈'
  if (primaryMode.value === 'next') return '继续下一节'
  if (primaryMode.value === 'course') return '返回课程目录'
  return '提交本节作品'
})

const primaryHint = computed(() => {
  if (primaryMode.value === 'feedback') return '教师已批改你提交的作品，查看圈点批注与评分建议'
  if (primaryMode.value === 'next') return `下一节：${nextTask.value?.taskTitle || ''}`
  if (primaryMode.value === 'course') return '本课程任务已全部完成，可返回目录复习'
  return '完成本节后提交作业/作品，教师会在线圈点批注'
})

async function goFeedback() {
  sideTab.value = 'homework'
  await nextTick()
  document.querySelector('.homework-feedback')?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

async function goPrimaryAction() {
  if (primaryMode.value === 'feedback') {
    await goFeedback()
    return
  }
  if (primaryMode.value === 'next' && nextTask.value) {
    router.push(`/study/${nextTask.value.id}`)
    return
  }
  if (primaryMode.value === 'course') {
    router.push(`/courses/${data.value?.course?.id || ''}`)
    return
  }
  sideTab.value = 'homework'
  await nextTick()
  document.querySelector('.side-panel')?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

async function toggleFullscreen() {
  const el = playerEl.value
  if (!el) return
  try {
    if (document.fullscreenElement) {
      await document.exitFullscreen()
    } else {
      await el.requestFullscreen()
    }
  } catch {
    theaterMode.value = !theaterMode.value
  }
}

onMounted(() => {
  loadTask()
  window.addEventListener('keydown', onKeyDown)
})
watch(taskId, () => {
  stopPlayback()
  loadTask()
})
watch(() => route.query.tab, (tab) => {
  if (typeof tab === 'string' && tab) sideTab.value = tab
})
onBeforeUnmount(() => {
  stopPlayback()
  window.removeEventListener('keydown', onKeyDown)
})

function drawDemoFrame() {
  const cvs = canvasRef.value
  if (!cvs || !data.value) return
  const ctx = cvs.getContext('2d')
  if (!ctx) return

  const w = cvs.width
  const h = cvs.height
  const t = currentSec.value

  const grad = ctx.createLinearGradient(0, 0, w, h)
  grad.addColorStop(0, '#0f172a')
  grad.addColorStop(1, '#1e1b4b')
  ctx.fillStyle = grad
  ctx.fillRect(0, 0, w, h)

  // Grid lines
  ctx.strokeStyle = 'rgba(148,163,184,0.12)'
  ctx.lineWidth = 1
  for (let x = 0; x < w; x += 60) {
    ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, h); ctx.stroke()
  }
  for (let y = 0; y < h; y += 60) {
    ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(w, y); ctx.stroke()
  }

  // Animated digital painting wireframe / PBR sphere demonstration
  const cx = w * 0.52
  const cy = h * 0.48
  const r = 110 + Math.sin(t * 0.4) * 8
  const sphereGrad = ctx.createRadialGradient(cx - 35, cy - 35, 12, cx, cy, r)
  sphereGrad.addColorStop(0, '#38bdf8')
  sphereGrad.addColorStop(0.6, '#6366f1')
  sphereGrad.addColorStop(1, '#020617')
  ctx.fillStyle = sphereGrad
  ctx.beginPath()
  ctx.arc(cx, cy, r, 0, Math.PI * 2)
  ctx.fill()

  // Simulated brush stroke trace
  ctx.strokeStyle = '#f472b6'
  ctx.lineWidth = 4
  ctx.beginPath()
  for (let i = 0; i < 40; i++) {
    const px = 140 + i * 16
    const py = h * 0.72 + Math.sin((i + t) * 0.35) * 24
    if (i === 0) ctx.moveTo(px, py)
    else ctx.lineTo(px, py)
  }
  ctx.stroke()

  // HUD overlay
  ctx.fillStyle = 'rgba(15, 23, 42, 0.78)'
  ctx.fillRect(20, 20, w - 40, 52)
  ctx.fillStyle = '#f8fafc'
  ctx.font = 'bold 18px Microsoft YaHei, sans-serif'
  ctx.fillText(`1920×1080P 演示流 ｜ ${data.value.task.taskTitle}`, 34, 52)

  ctx.fillStyle = '#38bdf8'
  ctx.font = '14px Consolas, monospace'
  ctx.fillText(
    `XP-Pen 8192级压感实时教学演示 | 播放进度: ${formatTime(currentSec.value)} / ${formatTime(data.value.task.DurationSeconds || data.value.task.durationSeconds)} | 倍速 ${playbackRate.value}x`,
    34,
    h - 24,
  )
}

function formatTime(sec: number) {
  const m = Math.floor(sec / 60)
  const s = Math.floor(sec % 60)
  return `${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`
}

function togglePlay() {
  if (usingVideo.value) {
    const video = videoEl.value
    if (!video) return
    if (video.paused) {
      void video.play()
    } else {
      video.pause()
    }
    return
  }
  if (playing.value) stopPlayback()
  else startPlayback()
}

function startPlayback() {
  if (playing.value) return
  playing.value = true
  animTimer = window.setInterval(async () => {
    if (!data.value) return
    const dur = data.value.task.durationSeconds || 1800
    currentSec.value = Math.min(dur, currentSec.value + playbackRate.value)
    drawDemoFrame()
    heartbeatTick += 1
    if (heartbeatTick % 8 === 0) {
      await sendHeartbeat(false, 8 * playbackRate.value)
    }
    if (currentSec.value >= dur) {
      stopPlayback()
      await sendHeartbeat(true, 5)
    }
  }, 1000)
}

function stopPlayback() {
  playing.value = false
  if (animTimer !== null) {
    clearInterval(animTimer)
    animTimer = null
  }
  if (videoEl.value && !videoEl.value.paused) videoEl.value.pause()
}

function onVideoLoaded() {
  const video = videoEl.value
  if (!video) return
  const resume = Number(data.value?.lastPositionSeconds || 0)
  if (resume > 0 && Number.isFinite(video.duration)) {
    video.currentTime = Math.min(resume, Math.max(0, video.duration - 0.5))
  }
  lastVideoHeartbeatSec = Math.floor(video.currentTime)
  video.playbackRate = playbackRate.value
}

function onVideoSeeking() {
  lastVideoHeartbeatSec = Math.floor(videoEl.value?.currentTime || 0)
}

function onVideoTimeUpdate() {
  const video = videoEl.value
  if (!video) return
  currentSec.value = Math.floor(video.currentTime)
  if (currentSec.value - lastVideoHeartbeatSec >= 15) {
    const delta = Math.max(1, currentSec.value - lastVideoHeartbeatSec)
    lastVideoHeartbeatSec = currentSec.value
    void sendHeartbeat(false, Math.min(delta, 300))
  }
}

async function onVideoEnded() {
  const video = videoEl.value
  currentSec.value = Math.floor(video?.duration || taskDuration())
  await sendHeartbeat(true, 1, false)
  if (data.value) data.value.isCompleted = true
}

async function sendHeartbeat(markCompleted = false, deltaSeconds = 15, reloadAfter = true) {
  if (!data.value) return
  const devType = window.innerWidth < 600 ? 'mobile' : window.innerWidth < 1024 ? 'ipad' : 'pc'
  await http.post('/learning/heartbeat', {
    courseId: data.value.course.id,
    taskId: taskId.value,
    deltaSeconds,
    lastPositionSeconds: Math.floor(currentSec.value),
    markCompleted,
    deviceType: devType,
  })
  if (markCompleted) {
    ElMessage.success('已记录学习进度并标记当前任务完成')
    if (reloadAfter) await loadTask()
  }
}

async function submitQuestion() {
  if (!qaForm.value.title.trim()) return ElMessage.warning('请输入问题标题')
  const fd = new FormData()
  fd.append('courseId', String(data.value.course.id))
  fd.append('taskId', String(taskId.value))
  fd.append('title', qaForm.value.title)
  fd.append('content', qaForm.value.content)
  if (qaAttachment.value) fd.append('attachment', qaAttachment.value)
  await http.post('/learning/questions', fd, { timeout: 0 })
  ElMessage.success('提问已提交（含云附件）')
  qaForm.value = { title: '', content: '' }
  qaAttachment.value = null
  await loadTask()
}

async function replyQuestion(qId: number) {
  const txt = replyText.value[qId]
  if (!txt?.trim()) return
  await http.post(`/learning/questions/${qId}/reply`, { replyContent: txt })
  ElMessage.success('回复成功')
  await loadTask()
}

async function saveNote() {
  if (!noteContent.value.trim()) return ElMessage.warning('请输入笔记内容')
  const stamp = `@${formatTime(currentSec.value)}`
  const finalContent = noteContent.value.trim().startsWith('@')
    ? noteContent.value.trim()
    : `${stamp} ${noteContent.value.trim()}`
  await http.post('/learning/notes', {
    courseId: data.value.course.id,
    taskId: taskId.value,
    content: finalContent,
    isSharedToClassmates: shareToClassmates.value,
  })
  ElMessage.success(shareToClassmates.value ? '笔记已保存（含视频时间戳）并分享至课程详细页笔记区' : '个人笔记已保存')
  noteContent.value = ''
  await loadTask()
}

function parseNoteTimestamp(content: string): { stamp: string; sec: number; body: string } | null {
  const m = content.match(/^@(\d{2}):(\d{2})\s*(.*)$/)
  if (!m) return null
  return { stamp: `@${m[1]}:${m[2]}`, sec: Number(m[1]) * 60 + Number(m[2]), body: m[3] }
}

function seekTo(sec: number) {
  if (usingVideo.value && videoEl.value) {
    videoEl.value.currentTime = Math.min(sec, videoEl.value.duration || sec)
    return
  }
  currentSec.value = sec
  drawDemoFrame()
}

async function submitHomework() {
  if (!hwForm.value.title.trim()) return ElMessage.warning('请输入作业/作品标题')
  const fd = new FormData()
  fd.append('courseId', String(data.value.course.id))
  fd.append('taskId', String(taskId.value))
  fd.append('submissionType', hwForm.value.submissionType)
  fd.append('title', hwForm.value.title)
  fd.append('description', hwForm.value.description)
  if (hwFile.value) fd.append('file', hwFile.value)
  await http.post('/works', fd, { timeout: 0 })
  ElMessage.success('作业/作品已上传，等待教师反馈与打分')
  hwForm.value.title = ''
  hwForm.value.description = ''
  hwFile.value = null
  await loadTask()
}

function defaultApptRange(): [Date, Date] {
  const start = new Date()
  start.setSeconds(0, 0)
  start.setMinutes(0)
  start.setHours(start.getHours() + 1)
  const end = new Date(start.getTime() + 30 * 60 * 1000)
  return [start, end]
}

function pad2(n: number) {
  return String(n).padStart(2, '0')
}

function formatDateTime(d: Date) {
  return `${d.getFullYear()}-${pad2(d.getMonth() + 1)}-${pad2(d.getDate())} ${pad2(d.getHours())}:${pad2(d.getMinutes())}`
}

function disablePastDate(date: Date) {
  const today = new Date()
  today.setHours(0, 0, 0, 0)
  return date.getTime() < today.getTime()
}

function openAppointment(hwId: number) {
  apptForm.value.homeworkId = hwId
  apptForm.value.topicNote = ''
  apptRange.value = defaultApptRange()
  apptDialogVisible.value = true
}

async function submitAppointment() {
  if (!apptRange.value?.[0] || !apptRange.value?.[1]) return ElMessage.warning('请选择预约时间段')
  const [start, end] = apptRange.value
  if (start.getTime() <= Date.now()) return ElMessage.warning('预约开始时间不能早于当前时间')
  if (end.getTime() <= start.getTime()) return ElMessage.warning('结束时间必须晚于开始时间')
  const sameDay = start.toDateString() === end.toDateString()
  const preferredTime = sameDay
    ? `${formatDateTime(start)}-${pad2(end.getHours())}:${pad2(end.getMinutes())}`
    : `${formatDateTime(start)} 至 ${formatDateTime(end)}`
  await http.post(`/works/${apptForm.value.homeworkId}/appointments`, {
    preferredTime,
    topicNote: apptForm.value.topicNote,
  })
  ElMessage.success('已发起预约反馈申请')
  apptDialogVisible.value = false
  await loadTask()
}
</script>

<template>
  <div class="page-container" v-loading="loading">
    <div v-if="loadError && !data" class="section-card">
      <el-empty :description="loadError">
        <el-button type="primary" @click="loadTask">重新加载</el-button>
        <el-button @click="router.push('/student')">返回学习中心</el-button>
      </el-empty>
    </div>
    <div v-else-if="loading && !data" class="section-card">
      <el-skeleton :rows="8" animated />
    </div>
    <template v-else-if="data">
    <!-- [标题区] -->
    <div class="section-card flex-between study-header">
      <div>
        <SpecLabel spec="[标题区]" />
        <div style="font-size: 13px; color: var(--text-sub); margin-top: 4px">
          <el-button text size="small" @click="router.push(`/courses/${data.course.id}`)">{{ data.course.title }}</el-button>
          / {{ data.task.chapterTitle }} / {{ data.task.sectionTitle }}
        </div>
        <h2 style="margin: 4px 0 0">{{ data.task.taskTitle }}</h2>
      </div>
      <div class="study-actions">
        <el-button size="small" plain @click="theaterMode = !theaterMode">
          {{ theaterMode ? '退出剧场模式' : '剧场宽屏模式' }}
        </el-button>
        <el-button size="small" plain @click="toggleFullscreen">全屏播放</el-button>
        <el-tag :type="data.isCompleted ? 'success' : 'warning'">{{ data.isCompleted ? '已完成本任务' : '学习进行中' }}</el-tag>
        <el-button
          type="success"
          size="small"
          :plain="data.isCompleted"
          :disabled="data.isCompleted"
          @click="sendHeartbeat(true, 30)"
        >
          {{ data.isCompleted ? '已打卡完成' : '打卡完成本节' }}
        </el-button>
      </div>
    </div>

    <el-row :gutter="16">
      <!-- [学习区] -->
      <el-col :xs="24" :lg="theaterMode ? 24 : 15">
        <div class="section-card">
          <div class="flex-between" style="margin-bottom: 10px">
            <strong>课件学习 <SpecLabel spec="[学习区]" />（{{ data.task.resolution }} · 空格暂停 / ←→ 快进 15 秒）</strong>
            <el-tag size="small" type="info">{{ taskTypeLabel(data.task.taskType) }}</el-tag>
          </div>

          <div ref="playerEl" class="player-wrap">
            <template v-if="usingVideo">
              <video
                ref="videoEl"
                :src="mediaUrl"
                class="lesson-video"
                controls
                playsinline
                preload="metadata"
                @loadedmetadata="onVideoLoaded"
                @timeupdate="onVideoTimeUpdate"
                @seeking="onVideoSeeking"
                @ended="onVideoEnded"
              />
            </template>
            <template v-else>
              <div class="demo-note">{{ mediaError || '当前为演示课件（Canvas 教学演示），非正式 1080P 视频。' }}</div>
              <canvas ref="canvasRef" width="960" height="540" class="demo-canvas" />
              <div class="player-controls">
                <el-button type="primary" size="small" @click="togglePlay">{{ playing ? '暂停' : '播放' }}</el-button>
                <el-slider
                  v-model="currentSec"
                  :max="taskDuration()"
                  style="flex: 1; margin: 0 12px"
                  @change="drawDemoFrame"
                />
                <span class="player-time">{{ formatTime(currentSec) }} / {{ formatTime(taskDuration()) }}</span>
                <el-select v-model="playbackRate" size="small" style="width: 82px" @change="drawDemoFrame">
                  <el-option label="1.0x" :value="1" />
                  <el-option label="1.5x" :value="1.5" />
                  <el-option label="2.0x" :value="2" />
                </el-select>
              </div>
            </template>
          </div>

          <div class="player-next-actions">
            <div class="player-next-copy">
              <div class="player-next-label">下一步</div>
              <div class="player-next-hint">{{ primaryHint }}</div>
            </div>
            <div class="player-next-buttons">
              <el-button type="primary" size="large" @click="goPrimaryAction">{{ primaryLabel }}</el-button>
              <el-button v-if="gradedHomework && primaryMode !== 'feedback'" text type="primary" @click="goFeedback">
                查看教师反馈
              </el-button>
            </div>
          </div>

          <div v-if="data.task.articleContent" class="subtle-box" style="margin-top: 12px; font-size: 13px">
            <strong>图文课件说明：</strong>{{ data.task.articleContent }}
          </div>
        </div>
      </el-col>

      <!-- 右侧学习工具栏：[目录] [问答] [笔记] [作业反馈、预约反馈] -->
      <el-col v-show="!theaterMode" :xs="24" :lg="9">
        <div class="section-card side-panel">
          <el-tabs v-model="sideTab">
            <el-tab-pane name="catalog">
              <template #label>目录 <SpecLabel spec="[目录]" /></template>
              <div
                v-for="t in data.tasks"
                :key="t.id"
                class="side-task"
                :class="{ active: t.id === taskId }"
                @click="router.push(`/study/${t.id}`)"
              >
                <div style="font-size: 13px; font-weight: 600">{{ t.taskTitle }}</div>
                <div class="flex-between" style="font-size: 12px; color: var(--text-sub); margin-top: 4px">
                  <span>{{ t.sectionTitle }}</span>
                  <el-tag size="small" :type="t.completed ? 'success' : 'info'">{{ t.completed ? '已完成' : '未完成' }}</el-tag>
                </div>
              </div>
            </el-tab-pane>

            <el-tab-pane name="qa">
              <template #label>问答 <SpecLabel spec="[问答]" /></template>
              <div style="margin-bottom: 12px">
                <el-input v-model="qaForm.title" placeholder="提问标题" size="small" style="margin-bottom: 6px" />
                <el-input v-model="qaForm.content" type="textarea" :rows="2" placeholder="问题描述..." size="small" style="margin-bottom: 6px" />
                <div class="flex-between">
                  <label class="el-button el-button--small" style="cursor: pointer">
                    {{ qaAttachment ? `附件：${qaAttachment.name}` : '上传云附件' }}
                    <input type="file" style="display: none" @change="(e: any) => (qaAttachment = e.target.files?.[0] || null)" />
                  </label>
                  <el-button type="primary" size="small" @click="submitQuestion">提交提问</el-button>
                </div>
              </div>
              <el-divider />
              <div v-for="q in data.questions" :key="q.id" style="padding: 8px 0; border-bottom: 1px dashed var(--border-color); font-size: 13px">
                <div><strong>{{ q.title }}</strong> <span style="color: var(--text-sub)">({{ q.authorName }})</span></div>
                <div style="color: var(--text-sub); margin: 4px 0">{{ q.content }}</div>
                <div v-if="q.cloudAttachmentName">
                  <a :href="q.cloudAttachmentUrl" target="_blank" style="color: var(--brand)">📎 云附件：{{ q.cloudAttachmentName }}</a>
                </div>
                <div v-if="q.replyContent" class="success-callout" style="margin-top: 6px">
                  教师回复（{{ q.repliedByName }}）：{{ q.replyContent }}
                </div>
                <div v-else-if="auth.isTeacherOrAdmin" style="display: flex; gap: 6px; margin-top: 6px">
                  <el-input v-model="replyText[q.id]" size="small" placeholder="输入教师回复" />
                  <el-button size="small" type="primary" @click="replyQuestion(q.id)">回复</el-button>
                </div>
              </div>
              <el-empty v-if="!data.questions?.length" description="本节暂无问答" />
            </el-tab-pane>

            <el-tab-pane name="note">
              <template #label>笔记 <SpecLabel spec="[笔记]" /></template>
              <el-input v-model="noteContent" type="textarea" :rows="3" placeholder="撰写上课笔记（保存时自动记录当前视频时间戳，点击可跳转）..." />
              <div class="flex-between" style="margin: 8px 0 12px">
                <el-checkbox v-model="shareToClassmates">分享给学友（展示在课程详细页笔记区）</el-checkbox>
                <el-button type="primary" size="small" @click="saveNote">保存笔记 ({{ formatTime(currentSec) }})</el-button>
              </div>
              <el-divider>本节我的笔记与学友分享</el-divider>
              <div v-for="n in data.myNotes" :key="n.id" style="padding: 8px 0; border-bottom: 1px dashed var(--border-color); font-size: 13px">
                <div class="flex-between">
                  <el-tag size="small" :type="n.isSharedToClassmates ? 'success' : 'info'">{{ n.isSharedToClassmates ? '已分享学友' : '仅自己可见' }}</el-tag>
                  <el-button
                    v-if="parseNoteTimestamp(n.content || n.Content)"
                    size="small"
                    type="primary"
                    text
                    @click="seekTo(parseNoteTimestamp(n.content || n.Content)!.sec)"
                  >
                    跳转 {{ parseNoteTimestamp(n.content || n.Content)!.stamp }}
                  </el-button>
                </div>
                <div style="margin-top: 4px">{{ parseNoteTimestamp(n.content || n.Content)?.body || n.content || n.Content }}</div>
              </div>
              <el-empty v-if="!data.myNotes?.length" description="本节暂无笔记" />
            </el-tab-pane>

            <el-tab-pane name="homework">
              <template #label>作业与预约 <SpecLabel spec="[作业反馈、预约反馈]" /></template>
              <el-form label-position="top" size="small">
                <el-form-item label="提交类型">
                  <el-select v-model="hwForm.submissionType" style="width: 100%">
                    <el-option label="课程实训作业" value="homework" />
                    <el-option label="游戏美术类作品" value="game_art" />
                    <el-option label="影视动画类作品" value="film_animation" />
                  </el-select>
                </el-form-item>
                <el-form-item label="作品 / 作业标题">
                  <el-input v-model="hwForm.title" placeholder="例如：角色线稿与二分光影作业" />
                </el-form-item>
                <el-form-item label="说明与附件">
                  <el-input v-model="hwForm.description" type="textarea" :rows="2" placeholder="说明所使用的笔刷、数位板参数或问题" style="margin-bottom: 6px" />
                  <div class="flex-between">
                    <label class="el-button el-button--small" style="cursor: pointer">
                      {{ hwFile ? hwFile.name : '选择作品图片/工程文件' }}
                      <input type="file" style="display: none" @change="(e: any) => (hwFile = e.target.files?.[0] || null)" />
                    </label>
                    <el-button type="primary" size="small" @click="submitHomework">上传作业</el-button>
                  </div>
                </el-form-item>
              </el-form>
              <el-divider />
              <div class="homework-feedback">
                <div v-for="hw in data.myHomeworks" :key="hw.id" style="padding: 8px 0; border-bottom: 1px dashed var(--border-color); font-size: 13px">
                  <div class="flex-between">
                    <strong>{{ hw.title }} (v{{ hw.version }})</strong>
                    <el-tag size="small" :type="hw.status === 'graded' ? 'success' : 'warning'">
                      {{ hw.status === 'graded' ? `已打分 ${hw.score}分` : '待批改' }}
                    </el-tag>
                  </div>
                  <div v-if="hw.teacherFeedback" style="color: var(--surface-success-text); margin-top: 4px">教师反馈：{{ hw.teacherFeedback }}</div>
                  <img v-if="hw.annotationImageDataUrl" :src="hw.annotationImageDataUrl" style="width: 100%; border-radius: 6px; margin-top: 6px; border: 1px solid var(--border-color)" />
                  <div style="margin-top: 6px">
                    <el-button size="small" plain type="primary" @click="openAppointment(hw.id)">预约反馈</el-button>
                  </div>
                </div>
                <el-empty v-if="!data.myHomeworks?.length" description="尚未提交作业或作品" />
              </div>
            </el-tab-pane>
          </el-tabs>
        </div>
      </el-col>
    </el-row>

    <el-dialog v-model="apptDialogVisible" title="发起预约反馈" width="min(94vw, 420px)">
      <el-form label-position="top">
        <el-form-item label="期望预约时间段">
          <el-date-picker
            v-model="apptRange"
            type="datetimerange"
            start-placeholder="开始时间"
            end-placeholder="结束时间"
            format="YYYY-MM-DD HH:mm"
            :disabled-date="disablePastDate"
            style="width: 100%"
          />
        </el-form-item>
        <el-form-item label="预约辅导重点说明">
          <el-input v-model="apptForm.topicNote" type="textarea" :rows="3" placeholder="例如：希望教师重点批注人物面部结构与金属质感" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="apptDialogVisible = false">取消</el-button>
        <el-button type="primary" @click="submitAppointment">确认预约</el-button>
      </template>
    </el-dialog>
    </template>
  </div>
</template>

<style scoped>
.study-header {
  gap: 12px;
  flex-wrap: wrap;
}
.study-actions {
  display: flex;
  gap: 8px;
  align-items: center;
  justify-content: flex-end;
  flex-wrap: wrap;
}
@media (max-width: 768px) {
  .study-actions {
    width: 100%;
    justify-content: flex-start;
  }
}
.player-wrap {
  background: #020617;
  border-radius: 10px;
  overflow: hidden;
}
.demo-canvas {
  width: 100%;
  height: auto;
  display: block;
}
.lesson-video {
  width: 100%;
  display: block;
  background: #000;
  aspect-ratio: 16 / 9;
}
.demo-note {
  padding: 6px 12px;
  font-size: 12px;
  color: #cbd5e1;
  background: rgba(15, 23, 42, 0.92);
}
.player-controls {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
  padding: 10px 14px;
  background: #0f172a;
}
.player-time {
  color: #e2e8f0;
  font-size: 12px;
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
  min-width: 96px;
  text-align: right;
}
.player-next-actions {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  margin-top: 12px;
  padding: 12px 14px;
  border: 1px solid var(--border-color);
  border-radius: 10px;
  background: var(--bg-subtle);
}
.player-next-copy {
  min-width: 0;
  flex: 1;
}
.player-next-buttons {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}
.player-next-label {
  font-size: 12px;
  font-weight: 700;
  letter-spacing: 0.08em;
  color: var(--brand);
}
.player-next-hint {
  font-size: 13px;
  line-height: 1.55;
  color: var(--text-sub);
  margin-top: 2px;
}
@media (max-width: 768px) {
  .player-next-actions {
    align-items: stretch;
  }
  .player-next-buttons {
    width: 100%;
    flex-direction: column;
    align-items: stretch;
  }
  .player-next-actions .el-button {
    width: 100%;
  }
}
.side-task {
  padding: 10px;
  border-radius: 8px;
  border: 1px solid var(--border-color);
  margin-bottom: 8px;
  cursor: pointer;
}
.side-task.active {
  border-color: var(--brand);
  background: var(--surface-info);
}
</style>
