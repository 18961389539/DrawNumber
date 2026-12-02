<script setup lang="ts">
import { nextTick, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'

import { useUiStore } from '../../stores/ui'

const ui = useUiStore()
const router = useRouter()
const activeTab = ref('courses')

// 1. 课程管理
const courses = ref<any[]>([])
const createCourseVisible = ref(false)
const courseForm = ref({
  title: '',
  category: '数字绘画实训',
  courseType: '录播实训课',
  teachingPlanName: '2026数字绘画实训教学计划',
  description: '',
  requiredHours: 3,
})

// 课程文件批量管理
const fileDialogVisible = ref(false)
const currentFileCourse = ref<any>(null)
const courseFiles = ref<any[]>([])
const selectedFileIds = ref<number[]>([])
const batchUploadFiles = ref<FileList | null>(null)

// 章节与直播状态管理
const taskDialogVisible = ref(false)
const currentTaskCourse = ref<any>(null)
const courseTasks = ref<any[]>([])
const newTaskForm = ref({
  chapterIndex: 1,
  chapterTitle: '新增实训章节',
  sectionTitle: '第一节 实操演练',
  taskTitle: '',
  taskType: 'video',
  durationSeconds: 1800,
  isDemoLesson: false,
  liveStatus: '未开始',
})

// 2. 题目管理 & 组卷
const questions = ref<any[]>([])
const qSearch = ref({ questionType: '', courseId: undefined as number | undefined, keyword: '' })
const questionDialogVisible = ref(false)
const previewDialogVisible = ref(false)
const previewItem = ref<any>(null)
const editingQId = ref<number | null>(null)
const qForm = ref({
  courseId: 1,
  questionType: 'single',
  stem: '',
  optionsText: 'A. 选项一\nB. 选项二\nC. 选项三\nD. 选项四',
  correctAnswer: 'A',
  analysis: '',
  difficulty: '中等',
})
const examForm = ref({ courseId: 1, title: '', examCategory: '专项考试', durationMinutes: 45, questionIds: [] as number[] })
const examDialogVisible = ref(false)

// 3. 试卷批阅 & 作业批改
const examRecords = ref<any[]>([])
const gradeExamVisible = ref(false)
const activeRecord = ref<any>(null)
const gradeExamForm = ref({ subjectiveScore: 30, teacherComment: '完成度良好，概念清晰。' })

const works = ref<any[]>([])
const appointments = ref<any[]>([])

// 4. [游戏美术、影视动画类反馈机制] Canvas 圈点批注画板
const worksSubTab = ref('annotate')
const selectedWork = ref<any>(null)
const annoCanvasRef = ref<HTMLCanvasElement | null>(null)
const annoTool = ref<'pen' | 'circle' | 'rect' | 'arrow' | 'text'>('pen')
const brushColor = ref('#ef4444')
const brushWidth = ref(4)
const isDrawing = ref(false)
const compareOriginal = ref(false)
const undoStack = ref<ImageData[]>([])
const redoStack = ref<ImageData[]>([])
const textAnnoDialog = ref(false)
const textAnnoInput = ref('注意此处结构与受光面过渡')
const textAnnoPt = ref({ x: 60, y: 60 })
const workGradeForm = ref({ score: 90, teacherFeedback: '', status: 'graded' })
let baseImg: HTMLImageElement | null = null
let origImg: HTMLImageElement | null = null
let startPt = { x: 0, y: 0 }
let dragSnapshot: ImageData | null = null

// 预约反馈处理
const apptEditVisible = ref(false)
const activeAppt = ref<any>(null)
const apptForm = ref({ status: 'completed', feedbackConclusion: '' })

async function loadAll() {
  const [cRes, qRes, rRes, wRes, aRes] = await Promise.all([
    http.get('/courses?teachingOnly=true'),
    http.get('/exams/questions'),
    http.get('/exams/records/all'),
    http.get('/works'),
    http.get('/works/appointments'),
  ])
  courses.value = cRes.data
  questions.value = qRes.data
  examRecords.value = rRes.data
  works.value = wRes.data
  appointments.value = aRes.data

  if (courses.value.length > 0 && !qForm.value.courseId) qForm.value.courseId = courses.value[0].id
  if (!selectedWork.value && works.value.length > 0) {
    selectWorkForAnnotation(works.value[0])
  }
}

onMounted(loadAll)

async function createCourse() {
  if (!courseForm.value.title.trim()) return ElMessage.warning('请输入课程名称')
  await http.post('/courses', courseForm.value)
  ElMessage.success('课程已创建，可在[在教课程列表]预览并点击[发布课程]')
  createCourseVisible.value = false
  courseForm.value.title = ''
  courseForm.value.description = ''
  await loadAll()
}

async function publishCourse(id: number) {
  await http.post(`/courses/${id}/publish`)
  ElMessage.success('课程已发布到平台前台')
  await loadAll()
}

async function openCourseFiles(course: any) {
  currentFileCourse.value = course
  const { data } = await http.get(`/courses/${course.id}/files`)
  courseFiles.value = data
  selectedFileIds.value = []
  fileDialogVisible.value = true
}

async function uploadBatchFiles() {
  if (!batchUploadFiles.value || batchUploadFiles.value.length === 0) return ElMessage.warning('请先选择文件')
  const fd = new FormData()
  Array.from(batchUploadFiles.value).forEach((f) => fd.append('files', f))
  fd.append('fileCategory', 'courseware')
  await http.post(`/courses/${currentFileCourse.value.id}/files/batch`, fd)
  ElMessage.success('批量上传课程文件成功')
  await openCourseFiles(currentFileCourse.value)
  await loadAll()
}

async function deleteSelectedFiles() {
  if (selectedFileIds.value.length === 0) return ElMessage.warning('请勾选要删除的文件')
  await http.delete(`/courses/${currentFileCourse.value.id}/files/batch`, { data: { fileIds: selectedFileIds.value } })
  ElMessage.success('已批量删除选中课件/资料')
  await openCourseFiles(currentFileCourse.value)
  await loadAll()
}

async function openCourseTasks(course: any) {
  currentTaskCourse.value = course
  const { data } = await http.get(`/courses/${course.id}`)
  courseTasks.value = data.tasks
  taskDialogVisible.value = true
}

async function addCourseTask() {
  if (!newTaskForm.value.taskTitle.trim()) return ElMessage.warning('请输入任务标题')
  await http.post(`/courses/${currentTaskCourse.value.id}/tasks`, newTaskForm.value)
  ElMessage.success('已添加章节学习任务')
  newTaskForm.value.taskTitle = ''
  await openCourseTasks(currentTaskCourse.value)
  await loadAll()
}

async function changeLiveStatus(task: any, liveStatus: string) {
  await http.put(`/courses/${currentTaskCourse.value.id}/tasks/${task.id}/live-status`, { liveStatus })
  task.liveStatus = liveStatus
  ElMessage.success(`直播状态已更新为：${liveStatus}`)
}

async function searchQuestions() {
  const { data } = await http.get('/exams/questions', { params: qSearch.value })
  questions.value = data
}

function openCreateQuestion() {
  editingQId.value = null
  qForm.value = {
    courseId: courses.value[0]?.id || 1,
    questionType: 'single',
    stem: '',
    optionsText: 'A. 选项一\nB. 选项二\nC. 选项三\nD. 选项四',
    correctAnswer: 'A',
    analysis: '',
    difficulty: '中等',
  }
  questionDialogVisible.value = true
}

function openEditQuestion(row: any) {
  editingQId.value = row.id
  qForm.value = {
    courseId: row.courseId,
    questionType: row.questionType,
    stem: row.stem,
    optionsText: (row.options || []).join('\n'),
    correctAnswer: row.correctAnswer,
    analysis: row.analysis,
    difficulty: row.difficulty,
  }
  questionDialogVisible.value = true
}

async function saveQuestion() {
  const payload = {
    ...qForm.value,
    options: qForm.value.optionsText.split('\n').map((s) => s.trim()).filter(Boolean),
  }
  if (editingQId.value) {
    await http.put(`/exams/questions/${editingQId.value}`, payload)
    ElMessage.success('题目已更新')
  } else {
    await http.post('/exams/questions', payload)
    ElMessage.success('题目创建成功')
  }
  questionDialogVisible.value = false
  await searchQuestions()
}

async function deleteQuestion(id: number) {
  await http.delete(`/exams/questions/${id}`)
  ElMessage.success('题目已删除')
  await searchQuestions()
}

async function createExam() {
  if (!examForm.value.title.trim() || examForm.value.questionIds.length === 0) return ElMessage.warning('请填写考试名称并勾选题目')
  await http.post('/exams', examForm.value)
  ElMessage.success('组卷发布成功，学生端[我的考试]可立即作答')
  examDialogVisible.value = false
}

function openGradeExam(rec: any) {
  activeRecord.value = rec
  gradeExamForm.value = { subjectiveScore: rec.subjectiveScore || 30, teacherComment: rec.teacherComment || '作答条理清晰，专业基础扎实。' }
  gradeExamVisible.value = true
}

async function submitGradeExam() {
  await http.post(`/exams/records/${activeRecord.value.id}/grade`, gradeExamForm.value)
  ElMessage.success('试卷批阅完成，已同步更新学生成绩与五维评估')
  gradeExamVisible.value = false
  await loadAll()
}

// Canvas annotation logic
async function selectWorkForAnnotation(w: any) {
  selectedWork.value = w
  workGradeForm.value = {
    score: w.score ?? 90,
    teacherFeedback: w.teacherFeedback || '结构清晰，建议进一步强化明暗交界线过渡与金属高光质感。',
    status: 'graded',
  }
  await nextTick()
  const cvs = annoCanvasRef.value
  if (!cvs) return
  const ctx = cvs.getContext('2d')
  if (!ctx) return

  const src = w.annotationImageDataUrl || w.previewImageUrl
  const origSrc = w.previewImageUrl || src
  undoStack.value = []
  redoStack.value = []
  compareOriginal.value = false
  ctx.clearRect(0, 0, cvs.width, cvs.height)
  ctx.fillStyle = '#0f172a'
  ctx.fillRect(0, 0, cvs.width, cvs.height)

  if (origSrc) {
    const oi = new Image()
    oi.crossOrigin = 'anonymous'
    oi.onload = () => { origImg = oi }
    oi.src = origSrc
  } else {
    origImg = null
  }

  if (src) {
    const img = new Image()
    img.crossOrigin = 'anonymous'
    img.onload = () => {
      baseImg = img
      ctx.drawImage(img, 0, 0, cvs.width, cvs.height)
    }
    img.src = src
  } else {
    baseImg = null
    ctx.fillStyle = '#e2e8f0'
    ctx.font = 'bold 20px Microsoft YaHei, sans-serif'
    ctx.fillText(`待批注作品：${w.title}`, 40, 220)
  }
}

function getCanvasPoint(ev: PointerEvent) {
  const cvs = annoCanvasRef.value!
  const rect = cvs.getBoundingClientRect()
  return {
    x: ((ev.clientX - rect.left) / rect.width) * cvs.width,
    y: ((ev.clientY - rect.top) / rect.height) * cvs.height,
  }
}

function pushUndoSnapshot() {
  const cvs = annoCanvasRef.value
  if (!cvs) return
  const ctx = cvs.getContext('2d')!
  undoStack.value.push(ctx.getImageData(0, 0, cvs.width, cvs.height))
  if (undoStack.value.length > 25) undoStack.value.shift()
  redoStack.value = []
}

function undoCanvas() {
  const cvs = annoCanvasRef.value
  if (!cvs || undoStack.value.length === 0) return
  const ctx = cvs.getContext('2d')!
  redoStack.value.push(ctx.getImageData(0, 0, cvs.width, cvs.height))
  const prev = undoStack.value.pop()!
  ctx.putImageData(prev, 0, 0)
}

function redoCanvas() {
  const cvs = annoCanvasRef.value
  if (!cvs || redoStack.value.length === 0) return
  const ctx = cvs.getContext('2d')!
  undoStack.value.push(ctx.getImageData(0, 0, cvs.width, cvs.height))
  const next = redoStack.value.pop()!
  ctx.putImageData(next, 0, 0)
}

function onPointerDown(ev: PointerEvent) {
  const cvs = annoCanvasRef.value
  if (!cvs || compareOriginal.value) return
  const ctx = cvs.getContext('2d')!
  const pt = getCanvasPoint(ev)

  if (annoTool.value === 'text') {
    textAnnoPt.value = pt
    textAnnoDialog.value = true
    return
  }

  pushUndoSnapshot()
  isDrawing.value = true
  startPt = pt
  dragSnapshot = ctx.getImageData(0, 0, cvs.width, cvs.height)
  ctx.strokeStyle = brushColor.value
  ctx.lineWidth = Math.max(2, brushWidth.value * (ev.pressure > 0 ? ev.pressure * 1.5 : 1))
  ctx.lineCap = 'round'
  ctx.lineJoin = 'round'
  if (annoTool.value === 'pen') {
    ctx.beginPath()
    ctx.moveTo(pt.x, pt.y)
  }
}

function onPointerMove(ev: PointerEvent) {
  if (!isDrawing.value || !annoCanvasRef.value) return
  const cvs = annoCanvasRef.value
  const ctx = cvs.getContext('2d')!
  const pt = getCanvasPoint(ev)
  if (annoTool.value === 'pen') {
    ctx.lineTo(pt.x, pt.y)
    ctx.stroke()
    return
  }
  if (dragSnapshot) ctx.putImageData(dragSnapshot, 0, 0)
  ctx.strokeStyle = brushColor.value
  ctx.lineWidth = brushWidth.value
  ctx.beginPath()
  if (annoTool.value === 'rect') {
    ctx.strokeRect(startPt.x, startPt.y, pt.x - startPt.x, pt.y - startPt.y)
  } else if (annoTool.value === 'circle') {
    const rx = Math.abs(pt.x - startPt.x) / 2
    const ry = Math.abs(pt.y - startPt.y) / 2
    const cx = (startPt.x + pt.x) / 2
    const cy = (startPt.y + pt.y) / 2
    ctx.ellipse(cx, cy, Math.max(2, rx), Math.max(2, ry), 0, 0, Math.PI * 2)
    ctx.stroke()
  } else if (annoTool.value === 'arrow') {
    const headLen = 14
    const angle = Math.atan2(pt.y - startPt.y, pt.x - startPt.x)
    ctx.moveTo(startPt.x, startPt.y)
    ctx.lineTo(pt.x, pt.y)
    ctx.lineTo(pt.x - headLen * Math.cos(angle - Math.PI / 6), pt.y - headLen * Math.sin(angle - Math.PI / 6))
    ctx.moveTo(pt.x, pt.y)
    ctx.lineTo(pt.x - headLen * Math.cos(angle + Math.PI / 6), pt.y - headLen * Math.sin(angle + Math.PI / 6))
    ctx.stroke()
  }
}

function onPointerUp() {
  isDrawing.value = false
  dragSnapshot = null
}

function toggleCompareOriginal() {
  const cvs = annoCanvasRef.value
  if (!cvs) return
  const ctx = cvs.getContext('2d')!
  compareOriginal.value = !compareOriginal.value
  if (compareOriginal.value) {
    dragSnapshot = ctx.getImageData(0, 0, cvs.width, cvs.height)
    if (origImg) ctx.drawImage(origImg, 0, 0, cvs.width, cvs.height)
  } else if (dragSnapshot) {
    ctx.putImageData(dragSnapshot, 0, 0)
    dragSnapshot = null
  }
}

function confirmTextAnnotation() {
  const cvs = annoCanvasRef.value
  if (!cvs || !textAnnoInput.value.trim()) return
  pushUndoSnapshot()
  const ctx = cvs.getContext('2d')!
  ctx.font = `bold ${Math.max(18, brushWidth.value * 4)}px Microsoft YaHei, sans-serif`
  ctx.fillStyle = brushColor.value
  ctx.fillText(textAnnoInput.value.trim(), textAnnoPt.value.x, textAnnoPt.value.y)
  textAnnoDialog.value = false
}

function resetCanvas() {
  const cvs = annoCanvasRef.value
  if (!cvs) return
  pushUndoSnapshot()
  const ctx = cvs.getContext('2d')!
  ctx.clearRect(0, 0, cvs.width, cvs.height)
  if (origImg) ctx.drawImage(origImg, 0, 0, cvs.width, cvs.height)
  else if (baseImg) ctx.drawImage(baseImg, 0, 0, cvs.width, cvs.height)
}

async function saveWorkFeedback() {
  if (!selectedWork.value) return
  const dataUrl = annoCanvasRef.value ? annoCanvasRef.value.toDataURL('image/png') : undefined
  await http.post(`/works/${selectedWork.value.id}/feedback`, {
    ...workGradeForm.value,
    annotationImageDataUrl: dataUrl,
    annotationNotesJson: JSON.stringify([{ color: brushColor.value, updatedAt: new Date().toISOString() }]),
  })
  ElMessage.success('作品圈点批注、反馈及打分已保存')
  await loadAll()
}

function openApptDialog(a: any) {
  activeAppt.value = a
  apptForm.value = { status: 'completed', feedbackConclusion: a.feedbackConclusion || '已完成线上/实训室作品指导，建议按批注图调整光影层次。' }
  apptEditVisible.value = true
}

async function saveAppt() {
  await http.put(`/works/appointments/${activeAppt.value.id}`, apptForm.value)
  ElMessage.success('预约反馈状态已更新')
  apptEditVisible.value = false
  await loadAll()
}
</script>

<template>
  <div class="page-container">
    <div class="section-card flex-between">
      <div>
        <el-tag size="small" type="success">教师端 · 课程管理与作品反馈工作台</el-tag>
        <h2 style="margin: 6px 0 0">教师教学与课程管理工作台</h2>
      </div>
      <div style="display: flex; gap: 8px; flex-wrap: wrap">
        <el-button type="primary" @click="createCourseVisible = true">{{ ui.label('[创建课程]') }}</el-button>
        <el-button plain @click="router.push('/archive')">查看学生档案与评估</el-button>
      </div>
    </div>

    <div class="section-card">
      <el-tabs v-model="activeTab">
        <!-- 1. 课程管理：[在教课程列表] [创建课程] [发布课程] [预览课程] [课程文件] -->
        <el-tab-pane :label="ui.label('[在教课程列表] 与课程管理', '在教课程与管理')" name="courses">
          <el-table :data="courses" stripe class="desktop-table-only">
            <el-table-column prop="code" label="编号" width="90" />
            <el-table-column prop="title" label="课程名称" min-width="200" />
            <el-table-column prop="courseType" label="课程类型" width="120" />
            <el-table-column prop="teachingPlanName" label="教学计划名称" min-width="180" />
            <el-table-column label="发布状态" width="110">
              <template #default="{ row }">
                <el-tag :type="row.isPublished ? 'success' : 'warning'">{{ row.isPublished ? '已发布' : '未发布' }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column prop="fileCount" label="课件/工程数" width="110" />
            <el-table-column label="操作" width="380" fixed="right">
              <template #default="{ row }">
                <el-button size="small" @click="router.push(`/courses/${row.id}`)">{{ ui.label('[预览课程]') }}</el-button>
                <el-button v-if="!row.isPublished" size="small" type="success" @click="publishCourse(row.id)">{{ ui.label('[发布课程]') }}</el-button>
                <el-button size="small" type="primary" plain @click="openCourseFiles(row)">{{ ui.label('[课程文件]') }}</el-button>
                <el-button size="small" plain @click="openCourseTasks(row)">章节/直播</el-button>
              </template>
            </el-table-column>
          </el-table>

          <div class="mobile-cards-only">
            <div v-for="row in courses" :key="row.id" class="subtle-box">
              <div class="flex-between" style="margin-bottom: 4px">
                <el-tag size="small">{{ row.code }} · {{ row.courseType }}</el-tag>
                <el-tag size="small" :type="row.isPublished ? 'success' : 'warning'">{{ row.isPublished ? '已发布' : '未发布' }}</el-tag>
              </div>
              <div style="font-weight: 700; font-size: 14px; margin-bottom: 4px">{{ row.title }}</div>
              <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">{{ row.teachingPlanName }} · 资源 {{ row.fileCount }} 项</div>
              <div style="display: flex; gap: 6px; flex-wrap: wrap">
                <el-button size="small" @click="router.push(`/courses/${row.id}`)">{{ ui.label('[预览课程]') }}</el-button>
                <el-button v-if="!row.isPublished" size="small" type="success" @click="publishCourse(row.id)">{{ ui.label('[发布课程]') }}</el-button>
                <el-button size="small" type="primary" plain @click="openCourseFiles(row)">{{ ui.label('[课程文件]') }}</el-button>
                <el-button size="small" plain @click="openCourseTasks(row)">章节/直播</el-button>
              </div>
            </div>
          </div>
        </el-tab-pane>

        <!-- 2. 题目管理：[创建题目] [题目搜索] [题目操作] -->
        <el-tab-pane label="题目管理与组卷" name="questions">
          <div class="flex-between" style="margin-bottom: 12px">
            <div style="display: flex; gap: 8px; flex-wrap: wrap">
              <el-select v-model="qSearch.questionType" placeholder="按题型筛选" clearable style="width: 140px">
                <el-option label="单选题" value="single" />
                <el-option label="多选题" value="multiple" />
                <el-option label="判断题" value="judge" />
                <el-option label="填空题" value="fill" />
                <el-option label="主观/实操题" value="essay" />
              </el-select>
              <el-select v-model="qSearch.courseId" placeholder="按题目从属课程筛选" clearable style="width: 210px">
                <el-option v-for="c in courses" :key="c.id" :label="c.title" :value="c.id" />
              </el-select>
              <el-input v-model="qSearch.keyword" placeholder="关键词搜索" clearable style="width: 200px" />
              <el-button type="primary" @click="searchQuestions">{{ ui.label('[题目搜索]') }}</el-button>
            </div>
            <div style="display: flex; gap: 8px">
              <el-button type="success" @click="openCreateQuestion">{{ ui.label('[创建题目]') }}</el-button>
              <el-button type="warning" plain @click="examDialogVisible = true">组卷发布考试</el-button>
            </div>
          </div>

          <el-table :data="questions" stripe>
            <el-table-column prop="id" label="ID" width="70" />
            <el-table-column prop="questionType" label="题型" width="100" />
            <el-table-column prop="courseName" label="题目从属" width="190" />
            <el-table-column prop="stem" label="题干内容" min-width="260" />
            <el-table-column prop="correctAnswer" label="参考答案" width="140" />
            <el-table-column :label="ui.label('[题目操作]')" width="210" fixed="right">
              <template #default="{ row }">
                <el-button size="small" @click="previewItem = row; previewDialogVisible = true">预览</el-button>
                <el-button size="small" type="primary" plain @click="openEditQuestion(row)">编辑</el-button>
                <el-button size="small" type="danger" plain @click="deleteQuestion(row.id)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- 3. [试卷批阅] -->
        <el-tab-pane :label="ui.label('[试卷批阅]')" name="exam-grading">
          <el-table :data="examRecords" stripe class="desktop-table-only">
            <el-table-column prop="examTitle" label="试卷名称" min-width="200" />
            <el-table-column prop="studentName" label="学生姓名" width="120" />
            <el-table-column label="批阅状态" width="110">
              <template #default="{ row }">
                <el-tag :type="row.status === 'graded' ? 'success' : row.status === 'ungraded' ? 'warning' : 'info'">
                  {{ row.status === 'graded' ? '已批阅' : row.status === 'ungraded' ? '未批阅' : '未交卷' }}
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column prop="objectiveScore" label="客观题分" width="95" />
            <el-table-column prop="totalScore" label="总成绩" width="95" />
            <el-table-column prop="teacherComment" label="批阅评语" min-width="200" />
            <el-table-column label="操作" width="130" fixed="right">
              <template #default="{ row }">
                <el-button size="small" type="primary" :disabled="row.status === 'unsubmitted'" @click="openGradeExam(row)">批阅试卷</el-button>
              </template>
            </el-table-column>
          </el-table>

          <div class="mobile-cards-only">
            <div v-for="row in examRecords" :key="row.id" class="subtle-box">
              <div class="flex-between" style="margin-bottom: 4px">
                <strong>{{ row.studentName }}</strong>
                <el-tag size="small" :type="row.status === 'graded' ? 'success' : row.status === 'ungraded' ? 'warning' : 'info'">
                  {{ row.status === 'graded' ? `已批阅 ${row.totalScore}分` : row.status === 'ungraded' ? '未批阅' : '未交卷' }}
                </el-tag>
              </div>
              <div style="font-size: 13px; margin-bottom: 6px">{{ row.examTitle }}</div>
              <el-button size="small" type="primary" style="width: 100%" :disabled="row.status === 'unsubmitted'" @click="openGradeExam(row)">批阅试卷</el-button>
            </div>
          </div>
        </el-tab-pane>

        <!-- 4. [作业批改] 与 [游戏美术、影视动画类反馈机制] -->
        <el-tab-pane :label="ui.specBadgeMode ? '[作业批改] 与 [游戏美术、影视动画类反馈机制]' : '作业批改与作品反馈'" name="works-feedback">
          <el-radio-group v-model="worksSubTab" size="small" style="margin-bottom: 14px">
            <el-radio-button value="annotate">作品圈点批注与打分 ({{ works.length }})</el-radio-button>
            <el-radio-button value="appointments">学生预约反馈处理 ({{ appointments.length }})</el-radio-button>
          </el-radio-group>

          <el-row v-show="worksSubTab === 'annotate'" :gutter="16">
            <el-col :xs="24" :md="8">
              <h4 style="margin: 0 0 10px">学生提交作业与作品列表（点击进入圈点批注）</h4>
              <div
                v-for="w in works"
                :key="w.id"
                class="work-item"
                :class="{ active: selectedWork?.id === w.id }"
                @click="selectWorkForAnnotation(w)"
              >
                <div class="flex-between">
                  <el-tag size="small" :type="w.submissionType === 'homework' ? 'info' : 'danger'">
                    {{ w.submissionType === 'game_art' ? '游戏美术' : w.submissionType === 'film_animation' ? '影视动画' : '实训作业' }}
                  </el-tag>
                  <el-tag size="small" :type="w.status === 'graded' ? 'success' : 'warning'">
                    {{ w.status === 'graded' ? `${w.score}分 已评` : '待批改' }}
                  </el-tag>
                </div>
                <div style="font-weight: 600; margin-top: 6px; font-size: 14px">{{ w.title }}</div>
                <div style="font-size: 12px; color: var(--text-sub); margin-top: 2px">学员：{{ w.studentName }} ｜ {{ w.courseName }}</div>
              </div>
            </el-col>

            <el-col :xs="24" :md="16">
              <div v-if="selectedWork" style="border: 1px solid var(--border-color); border-radius: 10px; padding: 14px">
                <div class="flex-between" style="margin-bottom: 10px">
                  <strong>作品圈点批注：{{ selectedWork.title }}</strong>
                  <div style="display: flex; gap: 6px; align-items: center; flex-wrap: wrap">
                    <el-radio-group v-model="annoTool" size="small">
                      <el-radio-button value="pen">画笔</el-radio-button>
                      <el-radio-button value="circle">圆圈</el-radio-button>
                      <el-radio-button value="rect">矩形</el-radio-button>
                      <el-radio-button value="arrow">箭头</el-radio-button>
                      <el-radio-button value="text">文字</el-radio-button>
                    </el-radio-group>
                    <el-color-picker v-model="brushColor" size="small" />
                    <el-select v-model="brushWidth" size="small" style="width: 84px">
                      <el-option label="细 2px" :value="2" />
                      <el-option label="中 4px" :value="4" />
                      <el-option label="粗 8px" :value="8" />
                    </el-select>
                    <el-button size="small" :disabled="undoStack.length === 0" @click="undoCanvas">撤销</el-button>
                    <el-button size="small" :disabled="redoStack.length === 0" @click="redoCanvas">重做</el-button>
                    <el-button size="small" :type="compareOriginal ? 'warning' : 'default'" @click="toggleCompareOriginal">
                      {{ compareOriginal ? '返回批注图' : '原图对比' }}
                    </el-button>
                    <el-button size="small" @click="resetCanvas">重置原图</el-button>
                  </div>
                </div>
                <canvas
                  ref="annoCanvasRef"
                  width="760"
                  height="420"
                  class="anno-canvas"
                  @pointerdown="onPointerDown"
                  @pointermove="onPointerMove"
                  @pointerup="onPointerUp"
                  @pointerleave="onPointerUp"
                />
                <el-row :gutter="12" style="margin-top: 12px">
                  <el-col :xs="24" :sm="8">
                    <el-form-item label="批改评分">
                      <el-input-number v-model="workGradeForm.score" :min="0" :max="100" style="width: 100%" />
                    </el-form-item>
                  </el-col>
                  <el-col :xs="24" :sm="8">
                    <el-form-item label="状态">
                      <el-select v-model="workGradeForm.status" style="width: 100%">
                        <el-option label="批改通过" value="graded" />
                        <el-option label="退回修改" value="returned" />
                      </el-select>
                    </el-form-item>
                  </el-col>
                  <el-col :xs="24" :sm="8" style="display: flex; align-items: flex-end; padding-bottom: 18px">
                    <el-button type="primary" style="width: 100%" @click="saveWorkFeedback">保存批注与打分</el-button>
                  </el-col>
                </el-row>
                <el-input v-model="workGradeForm.teacherFeedback" type="textarea" :rows="2" placeholder="输入游戏美术/影视动画作品专业修改意见..." />
              </div>
            </el-col>
          </el-row>

          <div v-show="worksSubTab === 'appointments'">
          <el-table :data="appointments" stripe class="desktop-table-only">
            <el-table-column prop="studentName" label="预约学生" width="110" />
            <el-table-column prop="homeworkTitle" label="关联作品" min-width="180" />
            <el-table-column prop="preferredTime" label="预约时段" width="180" />
            <el-table-column prop="topicNote" label="预约问题说明" min-width="200" />
            <el-table-column label="状态" width="110">
              <template #default="{ row }">
                <el-tag :type="row.status === 'completed' ? 'success' : row.status === 'confirmed' ? 'primary' : 'warning'">
                  {{ row.status === 'completed' ? '已完成反馈' : row.status === 'confirmed' ? '已确认' : '待确认' }}
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column prop="feedbackConclusion" label="反馈结论" min-width="180" />
            <el-table-column label="操作" width="130" fixed="right">
              <template #default="{ row }">
                <el-button size="small" type="primary" plain @click="openApptDialog(row)">处理预约</el-button>
              </template>
            </el-table-column>
          </el-table>

          <div class="mobile-cards-only">
            <div v-for="row in appointments" :key="row.id" class="subtle-box">
              <div class="flex-between" style="margin-bottom: 4px">
                <strong>{{ row.studentName }} · {{ row.preferredTime }}</strong>
                <el-tag size="small" :type="row.status === 'completed' ? 'success' : row.status === 'confirmed' ? 'primary' : 'warning'">
                  {{ row.status === 'completed' ? '已完成反馈' : row.status === 'confirmed' ? '已确认' : '待确认' }}
                </el-tag>
              </div>
              <div style="font-size: 13px; margin-bottom: 4px">{{ row.homeworkTitle }}</div>
              <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">{{ row.topicNote }}</div>
              <el-button size="small" type="primary" plain style="width: 100%" @click="openApptDialog(row)">处理预约</el-button>
            </div>
          </div>
          </div>
        </el-tab-pane>
      </el-tabs>
    </div>

    <!-- [创建课程]弹窗 -->
    <el-dialog v-model="createCourseVisible" :title="ui.label('[创建课程]')" width="min(94vw, 520px)">
      <el-form label-position="top">
        <el-form-item label="课程名称"><el-input v-model="courseForm.title" placeholder="例如：数字原画光影构图实训" /></el-form-item>
        <el-form-item label="课程类型">
          <el-select v-model="courseForm.courseType" style="width: 100%">
            <el-option label="录播实训课" value="录播实训课" />
            <el-option label="培训项目" value="培训项目" />
            <el-option label="线下课程" value="线下课程" />
            <el-option label="直播活动" value="直播活动" />
          </el-select>
        </el-form-item>
        <el-form-item label="教学计划名称"><el-input v-model="courseForm.teachingPlanName" /></el-form-item>
        <el-form-item label="课程分类"><el-input v-model="courseForm.category" /></el-form-item>
        <el-form-item label="要求学时"><el-input-number v-model="courseForm.requiredHours" :min="1" :max="40" /></el-form-item>
        <el-form-item label="课程简介"><el-input v-model="courseForm.description" type="textarea" :rows="3" /></el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="createCourseVisible = false">取消</el-button>
        <el-button type="primary" @click="createCourse">创建课程（草稿）</el-button>
      </template>
    </el-dialog>

    <!-- [课程文件] 批量上传/删除弹窗 -->
    <el-dialog v-model="fileDialogVisible" :title="`${ui.label('[课程文件]')} 管理 - ${currentFileCourse?.title || ''}`" width="min(94vw, 700px)">
      <div class="flex-between" style="margin-bottom: 12px">
        <div style="display: flex; gap: 8px; align-items: center">
          <input type="file" multiple @change="(e: any) => (batchUploadFiles = e.target.files)" />
          <el-button type="primary" size="small" @click="uploadBatchFiles">批量上传课件/资料</el-button>
        </div>
        <el-button type="danger" size="small" plain @click="deleteSelectedFiles">批量删除选中 ({{ selectedFileIds.length }})</el-button>
      </div>
      <el-table :data="courseFiles" stripe @selection-change="(rows: any[]) => (selectedFileIds = rows.map((r) => r.id))">
        <el-table-column type="selection" width="48" />
        <el-table-column prop="packCode" label="编号" width="120" />
        <el-table-column prop="fileName" label="文件名" min-width="220" />
        <el-table-column prop="fileCategory" label="分类" width="120" />
        <el-table-column label="大小" width="90">
          <template #default="{ row }">{{ Math.max(1, Math.round(row.fileSizeBytes / 1024)) }} KB</template>
        </el-table-column>
      </el-table>
    </el-dialog>

    <!-- [创建题目/编辑] -->
    <el-dialog v-model="questionDialogVisible" :title="editingQId ? '编辑题目' : ui.label('[创建题目]')" width="min(94vw, 560px)">
      <el-form label-position="top">
        <el-form-item label="题目从属课程">
          <el-select v-model="qForm.courseId" style="width: 100%">
            <el-option v-for="c in courses" :key="c.id" :label="c.title" :value="c.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="题型">
          <el-select v-model="qForm.questionType" style="width: 100%">
            <el-option label="单选题" value="single" />
            <el-option label="多选题" value="multiple" />
            <el-option label="判断题" value="judge" />
            <el-option label="填空题" value="fill" />
            <el-option label="主观/实操题" value="essay" />
          </el-select>
        </el-form-item>
        <el-form-item label="题干"><el-input v-model="qForm.stem" type="textarea" :rows="2" /></el-form-item>
        <el-form-item label="选项（每行一项）"><el-input v-model="qForm.optionsText" type="textarea" :rows="4" /></el-form-item>
        <el-form-item label="标准答案"><el-input v-model="qForm.correctAnswer" /></el-form-item>
        <el-form-item label="题目解析"><el-input v-model="qForm.analysis" /></el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="questionDialogVisible = false">取消</el-button>
        <el-button type="primary" @click="saveQuestion">保存题目</el-button>
      </template>
    </el-dialog>

    <!-- 题目预览 -->
    <el-dialog v-model="previewDialogVisible" title="题目预览" width="min(94vw, 480px)">
      <div v-if="previewItem">
        <p><strong>题型：</strong>{{ previewItem.questionType }} ｜ <strong>从属：</strong>{{ previewItem.courseName }}</p>
        <p style="margin: 10px 0"><strong>题干：</strong>{{ previewItem.stem }}</p>
        <div v-for="opt in previewItem.options" :key="opt" style="padding: 3px 0">{{ opt }}</div>
        <p style="margin-top: 10px; color: #16a34a"><strong>标准答案：</strong>{{ previewItem.correctAnswer }}</p>
        <p style="color: #64748b"><strong>解析：</strong>{{ previewItem.analysis }}</p>
      </div>
    </el-dialog>

    <!-- 组卷弹窗 -->
    <el-dialog v-model="examDialogVisible" title="组卷发布考试" width="min(94vw, 560px)">
      <el-form label-position="top">
        <el-form-item label="所属课程">
          <el-select v-model="examForm.courseId" style="width: 100%">
            <el-option v-for="c in courses" :key="c.id" :label="c.title" :value="c.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="考试名称"><el-input v-model="examForm.title" placeholder="例如：数字绘画阶段专项测试" /></el-form-item>
        <el-form-item label="考试类别">
          <el-select v-model="examForm.examCategory" style="width: 100%">
            <el-option label="专项考试" value="专项考试" />
            <el-option label="培训项目考试" value="培训项目考试" />
            <el-option label="线下课程开班线上考试" value="线下课程开班线上考试" />
          </el-select>
        </el-form-item>
        <el-form-item label="选择纳入试卷的题目">
          <el-checkbox-group v-model="examForm.questionIds">
            <div v-for="q in questions" :key="q.id" style="margin-bottom: 4px">
              <el-checkbox :value="q.id">[{{ q.questionType }}] {{ q.stem }}</el-checkbox>
            </div>
          </el-checkbox-group>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="examDialogVisible = false">取消</el-button>
        <el-button type="primary" @click="createExam">发布考试</el-button>
      </template>
    </el-dialog>

    <!-- 试卷批阅弹窗 -->
    <el-dialog v-model="gradeExamVisible" :title="ui.label('[试卷批阅]')" width="min(94vw, 480px)">
      <div v-if="activeRecord">
        <p><strong>学生：</strong>{{ activeRecord.studentName }} ｜ <strong>客观题自动判分：</strong>{{ activeRecord.objectiveScore }} 分</p>
        <div style="background: #f8fafc; padding: 10px; border-radius: 6px; margin-bottom: 12px; font-size: 13px">
          <div><strong>答卷内容：</strong></div>
          <pre style="white-space: pre-wrap; margin: 4px 0 0">{{ JSON.stringify(activeRecord.answers, null, 2) }}</pre>
        </div>
        <el-form label-position="top">
          <el-form-item label="主观题人工评分"><el-input-number v-model="gradeExamForm.subjectiveScore" :min="0" :max="100" /></el-form-item>
          <el-form-item label="教师成绩评估评语"><el-input v-model="gradeExamForm.teacherComment" type="textarea" :rows="3" /></el-form-item>
        </el-form>
      </div>
      <template #footer>
        <el-button @click="gradeExamVisible = false">取消</el-button>
        <el-button type="primary" @click="submitGradeExam">确认批阅并发布成绩</el-button>
      </template>
    </el-dialog>

    <!-- 预约反馈处理弹窗 -->
    <el-dialog v-model="apptEditVisible" :title="ui.label('处理[预约反馈]', '处理预约反馈')" width="min(94vw, 460px)">
      <el-form label-position="top">
        <el-form-item label="预约状态">
          <el-select v-model="apptForm.status" style="width: 100%">
            <el-option label="已确认预约" value="confirmed" />
            <el-option label="已完成反馈" value="completed" />
          </el-select>
        </el-form-item>
        <el-form-item label="反馈结论与建议">
          <el-input v-model="apptForm.feedbackConclusion" type="textarea" :rows="3" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="apptEditVisible = false">取消</el-button>
        <el-button type="primary" @click="saveAppt">保存处理结果</el-button>
      </template>
    </el-dialog>

    <!-- 章节与直播状态管理弹窗 -->
    <el-dialog v-model="taskDialogVisible" :title="`章节与直播状态管理 - ${currentTaskCourse?.title || ''}`" width="min(94vw, 760px)">
      <div class="subtle-box" style="margin-bottom: 12px">
        <el-row :gutter="8">
          <el-col :span="8"><el-input v-model="newTaskForm.chapterTitle" placeholder="章标题" size="small" /></el-col>
          <el-col :span="8"><el-input v-model="newTaskForm.sectionTitle" placeholder="节标题" size="small" /></el-col>
          <el-col :span="8">
            <el-select v-model="newTaskForm.taskType" size="small" style="width: 100%">
              <el-option label="video (1080P视频)" value="video" />
              <el-option label="live (直播活动)" value="live" />
              <el-option label="article (图文课件)" value="article" />
              <el-option label="homework (实训作业)" value="homework" />
            </el-select>
          </el-col>
        </el-row>
        <div style="display: flex; gap: 8px; margin-top: 8px">
          <el-input v-model="newTaskForm.taskTitle" placeholder="学习任务标题" size="small" />
          <el-button type="primary" size="small" @click="addCourseTask">添加任务</el-button>
        </div>
      </div>
      <el-table :data="courseTasks" size="small" stripe>
        <el-table-column prop="chapterTitle" label="章节" width="170" />
        <el-table-column prop="taskTitle" label="任务标题" min-width="220" />
        <el-table-column prop="taskType" label="类型" width="90" />
        <el-table-column label="直播状态控制" width="160">
          <template #default="{ row }">
            <el-select v-if="row.taskType === 'live'" :model-value="row.liveStatus" size="small" @change="(v: string) => changeLiveStatus(row, v)">
              <el-option label="未开始" value="未开始" />
              <el-option label="直播中" value="直播中" />
              <el-option label="已结束" value="已结束" />
            </el-select>
            <span v-else style="color: var(--text-sub)">—</span>
          </template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button @click="taskDialogVisible = false">关闭</el-button>
      </template>
    </el-dialog>

    <!-- Canvas 文字批注弹窗（替代浏览器原生 prompt） -->
    <el-dialog v-model="textAnnoDialog" title="输入画布文字批注" width="min(94vw, 400px)">
      <el-input v-model="textAnnoInput" placeholder="请输入要标注在画布上的修改说明..." @keyup.enter="confirmTextAnnotation" />
      <template #footer>
        <el-button @click="textAnnoDialog = false">取消</el-button>
        <el-button type="primary" @click="confirmTextAnnotation">添加到画布</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.work-item {
  border: 1px solid var(--border-color);
  border-radius: 8px;
  padding: 10px 12px;
  margin-bottom: 8px;
  cursor: pointer;
}
.work-item.active {
  border-color: var(--brand);
  background: var(--surface-info);
}
.anno-canvas {
  width: 100%;
  height: auto;
  border-radius: 8px;
  border: 1px solid var(--border-color);
  cursor: crosshair;
  touch-action: none;
  display: block;
}
</style>
