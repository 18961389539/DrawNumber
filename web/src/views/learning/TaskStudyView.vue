<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import { useUiStore } from '../../stores/ui'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const ui = useUiStore()
const theaterMode = ref(false)

const taskId = computed(() => Number(route.params.taskId))
const data = ref<any>(null)
const sideTab = ref('catalog')

// 1080P Demo Player state (Canvas-driven interactive playback)
const canvasRef = ref<HTMLCanvasElement | null>(null)
const playing = ref(false)
const currentSec = ref(0)
const playbackRate = ref(1)
let animTimer: number | null = null
let heartbeatTick = 0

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
const apptForm = ref({ homeworkId: 0, preferredTime: '2026-12-06 14:30-15:00', topicNote: '' })
const apptDialogVisible = ref(false)

async function loadTask() {
  const res = await http.get(`/learning/task/${taskId.value}`)
  data.value = res.data
  currentSec.value = res.data.lastPositionSeconds || 0
  drawDemoFrame()
}

function onKeyDown(ev: KeyboardEvent) {
  const tag = (ev.target as HTMLElement)?.tagName
  if (tag === 'INPUT' || tag === 'TEXTAREA') return
  if (ev.code === 'Space') {
    ev.preventDefault()
    togglePlay()
  } else if (ev.code === 'ArrowRight' && data.value) {
    currentSec.value = Math.min(data.value.task.durationSeconds || 1800, currentSec.value + 15)
    drawDemoFrame()
  } else if (ev.code === 'ArrowLeft') {
    currentSec.value = Math.max(0, currentSec.value - 15)
    drawDemoFrame()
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
}

async function sendHeartbeat(markCompleted = false, deltaSeconds = 15) {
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
    await loadTask()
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
  await http.post('/learning/questions', fd)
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
  await http.post('/works', fd)
  ElMessage.success('作业/作品已上传，等待教师反馈与打分')
  hwForm.value.title = ''
  hwForm.value.description = ''
  hwFile.value = null
  await loadTask()
}

function openAppointment(hwId: number) {
  apptForm.value.homeworkId = hwId
  apptDialogVisible.value = true
}

async function submitAppointment() {
  await http.post(`/works/${apptForm.value.homeworkId}/appointments`, {
    preferredTime: apptForm.value.preferredTime,
    topicNote: apptForm.value.topicNote,
  })
  ElMessage.success('已发起预约反馈申请')
  apptDialogVisible.value = false
  await loadTask()
}
</script>

<template>
  <div class="page-container" v-if="data">
    <!-- [标题区] -->
    <div class="section-card flex-between">
      <div>
        <el-tag v-if="ui.specBadgeMode" size="small" type="primary">[标题区]</el-tag>
        <div style="font-size: 13px; color: var(--text-sub); margin-top: 4px">
          <el-button text size="small" @click="router.push(`/courses/${data.course.id}`)">{{ data.course.title }}</el-button>
          / {{ data.task.chapterTitle }} / {{ data.task.sectionTitle }}
        </div>
        <h2 style="margin: 4px 0 0">{{ data.task.taskTitle }}</h2>
      </div>
      <div style="display: flex; gap: 8px; align-items: center">
        <el-button size="small" plain @click="theaterMode = !theaterMode">
          {{ theaterMode ? '退出剧场模式' : '剧场宽屏模式' }}
        </el-button>
        <el-tag :type="data.isCompleted ? 'success' : 'warning'">{{ data.isCompleted ? '已完成本任务' : '学习进行中' }}</el-tag>
        <el-button type="success" size="small" @click="sendHeartbeat(true, 30)">打卡完成本节</el-button>
      </div>
    </div>

    <el-row :gutter="16">
      <!-- [学习区] -->
      <el-col :xs="24" :lg="theaterMode ? 24 : 15">
        <div class="section-card">
          <div class="flex-between" style="margin-bottom: 10px">
            <strong>{{ ui.specBadgeMode ? '[学习区]' : '课件学习' }}（{{ data.task.resolution }} 演示播放器 · 空格暂停 / ←→快进15s）</strong>
            <el-tag size="small" type="info">{{ data.task.taskType }}</el-tag>
          </div>

          <div class="player-wrap">
            <canvas ref="canvasRef" width="960" height="540" class="demo-canvas" />
            <div class="player-controls">
              <el-button type="primary" size="small" @click="togglePlay">{{ playing ? '暂停' : '播放教学视频' }}</el-button>
              <el-slider
                v-model="currentSec"
                :max="data.task.durationSeconds || 1800"
                style="flex: 1; margin: 0 12px"
                @change="drawDemoFrame"
              />
              <el-select v-model="playbackRate" size="small" style="width: 82px" @change="drawDemoFrame">
                <el-option label="1.0x" :value="1" />
                <el-option label="1.5x" :value="1.5" />
                <el-option label="2.0x" :value="2" />
              </el-select>
            </div>
          </div>

          <div v-if="data.task.articleContent" class="subtle-box" style="margin-top: 12px; font-size: 13px">
            <strong>图文课件说明：</strong>{{ data.task.articleContent }}
          </div>
        </div>
      </el-col>

      <!-- 右侧学习工具栏：[目录] [问答] [笔记] [作业反馈、预约反馈] -->
      <el-col v-show="!theaterMode" :xs="24" :lg="9">
        <div class="section-card">
          <el-tabs v-model="sideTab">
            <el-tab-pane :label="ui.specBadgeMode ? '[目录]' : '目录'" name="catalog">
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

            <el-tab-pane :label="ui.specBadgeMode ? '[问答]' : '问答'" name="qa">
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
            </el-tab-pane>

            <el-tab-pane :label="ui.specBadgeMode ? '[笔记]' : '笔记'" name="note">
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
                    v-if="parseNoteTimestamp(n.content)"
                    size="small"
                    type="primary"
                    text
                    @click="seekTo(parseNoteTimestamp(n.content)!.sec)"
                  >
                    跳转 {{ parseNoteTimestamp(n.content)!.stamp }}
                  </el-button>
                </div>
                <div style="margin-top: 4px">{{ parseNoteTimestamp(n.content)?.body || n.content }}</div>
              </div>
            </el-tab-pane>

            <el-tab-pane :label="ui.specBadgeMode ? '[作业反馈、预约反馈]' : '作业与预约'" name="homework">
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
            </el-tab-pane>
          </el-tabs>
        </div>
      </el-col>
    </el-row>

    <el-dialog v-model="apptDialogVisible" :title="ui.label('发起[预约反馈]', '发起预约反馈')" width="min(94vw, 420px)">
      <el-form label-position="top">
        <el-form-item label="期望预约时间段">
          <el-input v-model="apptForm.preferredTime" />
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
  </div>
</template>

<style scoped>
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
.player-controls {
  display: flex;
  align-items: center;
  padding: 10px 14px;
  background: #0f172a;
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
