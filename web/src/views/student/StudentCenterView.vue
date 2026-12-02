<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useUiStore } from '../../stores/ui'
import WorkCompareDialog from '../../components/WorkCompareDialog.vue'

const ui = useUiStore()
const router = useRouter()
const worksViewMode = ref<'gallery' | 'table'>('gallery')
const compareVisible = ref(false)
const compareWork = ref<any>(null)

function openCompare(w: any) {
  compareWork.value = w
  compareVisible.value = true
}
const mainTab = ref('courses')
const courseFilter = ref('all')
const examFilter = ref('all')
const groupTab = ref('joined')

const myCourses = ref<any[]>([])
const myExams = ref<any[]>([])
const groupData = ref<any>({ allGroups: [], joinedGroups: [], myTopics: [], repliedTopics: [], favoritedTopics: [], allTopics: [] })
const myWorks = ref<any[]>([])

// Topic creation & reply
const topicForm = ref({ groupId: 1, title: '', content: '', topicType: '话题' })
const replyInputs = ref<Record<number, string>>({})

// Exam taking dialog
const examDialog = ref(false)
const activePaper = ref<any>(null)
const examAnswers = ref<Record<string, string>>({})
const multiAnswers = ref<Record<string, string[]>>({})

async function loadAll() {
  const [cRes, eRes, gRes, wRes] = await Promise.all([
    http.get('/learning/my-courses'),
    http.get('/exams/my'),
    http.get('/learning/groups'),
    http.get('/works?mineOnly=true'),
  ])
  myCourses.value = cRes.data
  myExams.value = eRes.data
  groupData.value = gRes.data
  if (gRes.data.allGroups?.length) topicForm.value.groupId = gRes.data.allGroups[0].id
  myWorks.value = wRes.data
}

onMounted(loadAll)

const filteredCourses = computed(() => {
  if (courseFilter.value === 'completed') return myCourses.value.filter((c) => c.progressPercent >= 100)
  if (courseFilter.value === 'favorite') return myCourses.value.filter((c) => c.isFavorite)
  return myCourses.value
})

const filteredExams = computed(() => {
  if (examFilter.value === 'all') return myExams.value
  return myExams.value.filter((e) => e.status === examFilter.value)
})

function examStatusLabel(s: string) {
  return s === 'graded' ? '已批阅' : s === 'ungraded' ? '未批阅' : '未交卷'
}
function examStatusType(s: string) {
  return s === 'graded' ? 'success' : s === 'ungraded' ? 'warning' : 'danger'
}

async function openExam(examId: number) {
  const { data } = await http.get(`/exams/${examId}/paper`)
  activePaper.value = data
  examAnswers.value = { ...(data.record?.answers || {}) }
  multiAnswers.value = {}
  for (const q of data.questions) {
    if (q.questionType === 'multiple') {
      const prev = examAnswers.value[String(q.id)] || ''
      multiAnswers.value[String(q.id)] = prev ? prev.split(',') : []
    }
  }
  examDialog.value = true
}

async function submitExam() {
  for (const [qid, arr] of Object.entries(multiAnswers.value)) {
    examAnswers.value[qid] = [...arr].sort().join(',')
  }
  await http.post(`/exams/${activePaper.value.exam.id}/submit`, { answers: examAnswers.value })
  ElMessage.success('试卷已提交，可在[我的考试]查看批阅状态与成绩反馈')
  examDialog.value = false
  await loadAll()
}

async function joinGroup(groupId: number) {
  await http.post(`/learning/groups/${groupId}/join`)
  ElMessage.success('已加入学习小组')
  await loadAll()
}

async function createTopic() {
  if (!topicForm.value.title.trim()) return ElMessage.warning('请输入话题标题')
  await http.post(`/learning/groups/${topicForm.value.groupId}/topics`, topicForm.value)
  ElMessage.success('话题已发布')
  topicForm.value.title = ''
  topicForm.value.content = ''
  await loadAll()
}

async function replyTopic(topicId: number) {
  const txt = replyInputs.value[topicId]
  if (!txt?.trim()) return
  await http.post(`/learning/topics/${topicId}/reply`, { content: txt })
  replyInputs.value[topicId] = ''
  ElMessage.success('回复成功')
  await loadAll()
}

async function toggleFavTopic(topicId: number) {
  await http.post(`/learning/topics/${topicId}/favorite`)
  await loadAll()
}

const currentTopicList = computed(() => {
  if (groupTab.value === 'mine') return groupData.value.myTopics
  if (groupTab.value === 'replied') return groupData.value.repliedTopics
  if (groupTab.value === 'favorited') return groupData.value.favoritedTopics
  return groupData.value.allTopics
})

const stuSummary = computed(() => ({
  enrolled: myCourses.value.length,
  completed: myCourses.value.filter((c) => c.progressPercent >= 100).length,
  unsubmittedExams: myExams.value.filter((e) => e.status === 'unsubmitted').length,
  groups: groupData.value.joinedGroups.length,
}))
</script>

<template>
  <div class="page-container">
    <div class="section-card flex-between">
      <div>
        <el-tag v-if="ui.specBadgeMode" size="small" type="primary">学生端 · [学习中心]</el-tag>
        <h2 style="margin: 6px 0 0">我的实训学习中心</h2>
      </div>
      <div style="display: flex; gap: 10px; flex-wrap: wrap">
        <el-button type="primary" plain @click="router.push('/archive')">{{ ui.specBadgeMode ? '[学生档案功能] 与五维评估报告' : '职业档案与评估报告' }}</el-button>
        <el-button plain @click="router.push('/mobile')">{{ ui.specBadgeMode ? '切换 [手机端]' : '手机端学习' }}</el-button>
      </div>
    </div>

    <el-row :gutter="12" style="margin-bottom: 16px">
      <el-col :xs="12" :sm="6">
        <div class="subtle-box" style="text-align: center">
          <div style="font-size: 22px; font-weight: 700; color: var(--brand)">{{ stuSummary.enrolled }}</div>
          <div style="font-size: 12px; color: var(--text-sub)">在学课程</div>
        </div>
      </el-col>
      <el-col :xs="12" :sm="6">
        <div class="subtle-box" style="text-align: center">
          <div style="font-size: 22px; font-weight: 700; color: #16a34a">{{ stuSummary.completed }}</div>
          <div style="font-size: 12px; color: var(--text-sub)">已完成课程</div>
        </div>
      </el-col>
      <el-col :xs="12" :sm="6">
        <div class="subtle-box" style="text-align: center; cursor: pointer" @click="mainTab = 'exams'; examFilter = 'unsubmitted'">
          <div style="font-size: 22px; font-weight: 700; color: #f59e0b">{{ stuSummary.unsubmittedExams }}</div>
          <div style="font-size: 12px; color: var(--text-sub)">待交卷考试</div>
        </div>
      </el-col>
      <el-col :xs="12" :sm="6">
        <div class="subtle-box" style="text-align: center; cursor: pointer" @click="mainTab = 'groups'">
          <div style="font-size: 22px; font-weight: 700; color: #8b5cf6">{{ stuSummary.groups }}</div>
          <div style="font-size: 12px; color: var(--text-sub)">已加入小组</div>
        </div>
      </el-col>
    </el-row>

    <div class="section-card">
      <el-tabs v-model="mainTab">
        <!-- [我的课程] -->
        <el-tab-pane :label="ui.specBadgeMode ? '[我的课程]' : '我的课程'" name="courses">
          <div style="margin-bottom: 14px">
            <el-radio-group v-model="courseFilter" size="small">
              <el-radio-button value="all">全部课程</el-radio-button>
              <el-radio-button value="completed">已完成</el-radio-button>
              <el-radio-button value="favorite">已收藏</el-radio-button>
            </el-radio-group>
          </div>
          <el-row :gutter="14">
            <el-col v-for="c in filteredCourses" :key="c.id" :xs="24" :sm="12" :md="8" style="margin-bottom: 14px">
              <el-card shadow="hover">
                <div class="flex-between" style="margin-bottom: 6px">
                  <el-tag size="small">{{ c.code }}</el-tag>
                  <el-tag v-if="c.isFavorite" size="small" type="warning">★ 已收藏</el-tag>
                </div>
                <h4 style="margin: 4px 0">{{ c.title }}</h4>
                <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">{{ c.teachingPlanName }}</div>
                <el-progress :percentage="Math.round(c.progressPercent)" />
                <div style="margin-top: 10px">
                  <el-button type="primary" size="small" style="width: 100%" @click="router.push(`/courses/${c.id}`)">继续学习</el-button>
                </div>
              </el-card>
            </el-col>
          </el-row>
          <el-empty v-if="filteredCourses.length === 0" description="当前筛选下暂无课程">
            <el-button size="small" type="primary" plain @click="courseFilter = 'all'">查看全部课程</el-button>
          </el-empty>
        </el-tab-pane>

        <!-- 小组讨论 -->
        <el-tab-pane label="小组讨论（4类视图）" name="groups">
          <el-row :gutter="16">
            <el-col :xs="24" :md="9">
              <div class="subtle-box" style="margin-bottom: 12px">
                <h4 style="margin: 0 0 10px">发起新话题</h4>
                <el-select v-model="topicForm.groupId" style="width: 100%; margin-bottom: 8px">
                  <el-option v-for="g in groupData.allGroups" :key="g.id" :label="g.name" :value="g.id" />
                </el-select>
                <el-input v-model="topicForm.title" placeholder="话题标题" style="margin-bottom: 8px" />
                <el-input v-model="topicForm.content" type="textarea" :rows="3" placeholder="分享实训心得或问题..." style="margin-bottom: 8px" />
                <el-button type="primary" size="small" @click="createTopic">发布话题</el-button>
              </div>

              <div class="subtle-box">
                <h4 style="margin: 0 0 10px">实训小组列表</h4>
                <div v-for="g in groupData.allGroups" :key="g.id" class="flex-between" style="padding: 8px 0; border-bottom: 1px dashed var(--border-color)">
                  <div>
                    <div style="font-weight: 600; font-size: 13px">{{ g.name }}</div>
                    <div style="font-size: 12px; color: var(--text-sub)">{{ g.description }}</div>
                  </div>
                  <el-tag v-if="g.joined" size="small" type="success">已加入</el-tag>
                  <el-button v-else size="small" @click="joinGroup(g.id)">加入</el-button>
                </div>
              </div>
            </el-col>

            <el-col :xs="24" :md="15">
              <el-radio-group v-model="groupTab" size="small" style="margin-bottom: 12px">
                <el-radio-button value="joined">我加入的小组话题 ({{ groupData.joinedGroups.length }}组)</el-radio-button>
                <el-radio-button value="mine">我发起的话题 ({{ groupData.myTopics.length }})</el-radio-button>
                <el-radio-button value="replied">我回复的话题 ({{ groupData.repliedTopics.length }})</el-radio-button>
                <el-radio-button value="favorited">我收藏的话题 ({{ groupData.favoritedTopics.length }})</el-radio-button>
              </el-radio-group>

              <div v-for="t in currentTopicList" :key="t.id" class="topic-card">
                <div class="flex-between">
                  <div>
                    <el-tag size="small" style="margin-right: 6px">{{ t.groupName }}</el-tag>
                    <strong>{{ t.title }}</strong>
                  </div>
                  <el-button size="small" text :type="t.isFavorited ? 'warning' : ''" @click="toggleFavTopic(t.id)">
                    {{ t.isFavorited ? '★ 已收藏' : '☆ 收藏' }}
                  </el-button>
                </div>
                <div style="font-size: 13px; color: var(--text-sub); margin: 6px 0">{{ t.content }}</div>
                <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">发起人：{{ t.authorName }}</div>
                <div v-for="r in t.replies" :key="r.id" class="subtle-box" style="padding: 6px 10px; margin-bottom: 4px; font-size: 12px">
                  <strong>{{ r.authorName }}：</strong>{{ r.content }}
                </div>
                <div style="display: flex; gap: 6px; margin-top: 8px">
                  <el-input v-model="replyInputs[t.id]" size="small" placeholder="输入回复内容..." />
                  <el-button size="small" type="primary" @click="replyTopic(t.id)">回复</el-button>
                </div>
              </div>
              <el-empty v-if="currentTopicList.length === 0" description="当前分类暂无话题" />
            </el-col>
          </el-row>
        </el-tab-pane>

        <!-- [我的考试] -->
        <el-tab-pane :label="ui.specBadgeMode ? '[我的考试]' : '我的考试'" name="exams">
          <div style="margin-bottom: 14px">
            <el-radio-group v-model="examFilter" size="small">
              <el-radio-button value="all">全部考试</el-radio-button>
              <el-radio-button value="ungraded">未批阅</el-radio-button>
              <el-radio-button value="graded">已批阅</el-radio-button>
              <el-radio-button value="unsubmitted">未交卷</el-radio-button>
            </el-radio-group>
          </div>

          <el-table :data="filteredExams" stripe class="desktop-table-only">
            <el-table-column prop="title" label="考试名称" min-width="220" />
            <el-table-column prop="courseName" label="所属课程" min-width="160" />
            <el-table-column prop="examCategory" label="考试类别" width="150" />
            <el-table-column label="状态" width="110">
              <template #default="{ row }">
                <el-tag :type="examStatusType(row.status)">{{ examStatusLabel(row.status) }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column label="成绩反馈" width="120">
              <template #default="{ row }">
                <span v-if="row.status === 'graded'" style="font-weight: 700; color: #16a34a">{{ row.totalScore }} 分</span>
                <span v-else style="color: var(--text-sub)">—</span>
              </template>
            </el-table-column>
            <el-table-column prop="teacherComment" label="教学成绩评估反馈" min-width="200" />
            <el-table-column label="操作" width="120" fixed="right">
              <template #default="{ row }">
                <el-button size="small" :type="row.status === 'unsubmitted' ? 'primary' : 'info'" @click="openExam(row.examId)">
                  {{ row.status === 'unsubmitted' ? '立即答题' : '查看试卷' }}
                </el-button>
              </template>
            </el-table-column>
          </el-table>

          <div class="mobile-cards-only">
            <div v-for="row in filteredExams" :key="row.examId" class="subtle-box">
              <div class="flex-between" style="margin-bottom: 6px">
                <el-tag size="small" :type="examStatusType(row.status)">{{ examStatusLabel(row.status) }}</el-tag>
                <span v-if="row.status === 'graded'" style="font-weight: 700; color: #16a34a">{{ row.totalScore }} 分</span>
              </div>
              <div style="font-weight: 700; font-size: 14px; margin-bottom: 4px">{{ row.title }}</div>
              <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 6px">{{ row.courseName }} · {{ row.examCategory }}</div>
              <div v-if="row.teacherComment" style="font-size: 12px; color: var(--surface-success-text); margin-bottom: 8px">反馈：{{ row.teacherComment }}</div>
              <el-button size="small" style="width: 100%" :type="row.status === 'unsubmitted' ? 'primary' : 'info'" @click="openExam(row.examId)">
                {{ row.status === 'unsubmitted' ? '立即答题' : '查看试卷' }}
              </el-button>
            </div>
          </div>
          <el-empty v-if="filteredExams.length === 0" description="当前状态下暂无考试记录">
            <el-button size="small" type="primary" plain @click="examFilter = 'all'">查看全部考试</el-button>
          </el-empty>
        </el-tab-pane>

        <!-- 我的作业与作品反馈 -->
        <el-tab-pane label="我的作品与预约反馈" name="works">
          <div class="flex-between" style="margin-bottom: 12px">
            <span style="font-size: 13px; color: var(--text-sub)">点击作品缩略图可放大查看，支持原图与教师圈点批注图并排对比</span>
            <el-radio-group v-model="worksViewMode" size="small">
              <el-radio-button value="gallery">画廊视图</el-radio-button>
              <el-radio-button value="table">列表视图</el-radio-button>
            </el-radio-group>
          </div>

          <el-row v-if="worksViewMode === 'gallery'" :gutter="14">
            <el-col v-for="w in myWorks" :key="w.id" :xs="24" :sm="12" :md="8" style="margin-bottom: 14px">
              <el-card shadow="hover" :body-style="{ padding: '0px' }" style="overflow: hidden; border-radius: 10px">
                <el-image
                  v-if="w.annotationImageDataUrl || w.previewImageUrl"
                  :src="w.annotationImageDataUrl || w.previewImageUrl"
                  :preview-src-list="[w.previewImageUrl, w.annotationImageDataUrl].filter(Boolean)"
                  preview-teleported
                  fit="cover"
                  style="width: 100%; height: 168px; display: block; background: var(--bg-subtle)"
                />
                <div v-else class="subtle-box" style="height: 168px; display: flex; align-items: center; justify-content: center; border: none; border-radius: 0">
                  暂无图像预览
                </div>
                <div style="padding: 12px">
                  <div class="flex-between" style="margin-bottom: 6px">
                    <el-tag size="small" :type="w.submissionType === 'homework' ? 'info' : 'danger'">
                      {{ w.submissionType === 'game_art' ? '游戏美术' : w.submissionType === 'film_animation' ? '影视动画' : '实训作业' }}
                    </el-tag>
                    <el-tag size="small" :type="w.score != null ? 'success' : 'warning'">
                      {{ w.score != null ? `${w.score} 分` : '待评' }}
                    </el-tag>
                  </div>
                  <div style="font-weight: 700; font-size: 14px; margin-bottom: 4px">{{ w.title }}</div>
                  <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">{{ w.courseName }} ｜ v{{ w.version }}</div>
                  <div style="font-size: 12px; color: var(--surface-success-text); min-height: 32px; margin-bottom: 8px">
                    {{ w.teacherFeedback || '等待教师点评...' }}
                  </div>
                  <el-button size="small" type="primary" plain style="width: 100%" @click="openCompare(w)">
                    {{ w.annotationImageDataUrl ? '对比原图与批注' : '查看作品详情' }}
                  </el-button>
                </div>
              </el-card>
            </el-col>
          </el-row>

          <el-table v-else :data="myWorks" stripe>
            <el-table-column label="作品缩略图" width="110">
              <template #default="{ row }">
                <el-image
                  v-if="row.annotationImageDataUrl || row.previewImageUrl"
                  :src="row.annotationImageDataUrl || row.previewImageUrl"
                  :preview-src-list="[row.previewImageUrl, row.annotationImageDataUrl].filter(Boolean)"
                  preview-teleported
                  fit="cover"
                  style="width: 80px; height: 48px; border-radius: 6px; display: block"
                />
                <span v-else style="color: var(--text-sub)">—</span>
              </template>
            </el-table-column>
            <el-table-column prop="title" label="作品 / 作业名称" min-width="190" />
            <el-table-column prop="courseName" label="所属课程" width="150" />
            <el-table-column prop="submissionType" label="类型" width="110" />
            <el-table-column label="评分" width="85">
              <template #default="{ row }">{{ row.score != null ? `${row.score} 分` : '待评' }}</template>
            </el-table-column>
            <el-table-column prop="teacherFeedback" label="教师反馈" min-width="200" />
            <el-table-column label="对比" width="110" fixed="right">
              <template #default="{ row }">
                <el-button size="small" type="primary" plain @click="openCompare(row)">大图对比</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>
      </el-tabs>
    </div>

    <WorkCompareDialog v-model="compareVisible" :work="compareWork" />

    <el-dialog v-model="examDialog" :title="activePaper?.exam?.title || '在线考试'" width="min(94vw, 680px)">
      <div v-if="activePaper">
        <div v-for="(q, idx) in activePaper.questions" :key="q.id" style="margin-bottom: 16px; padding-bottom: 12px; border-bottom: 1px solid var(--border-color)">
          <div style="font-weight: 600; margin-bottom: 8px">{{ Number(idx) + 1 }}. [{{ q.questionType }}] {{ q.stem }}</div>

          <el-radio-group v-if="q.questionType === 'single' || q.questionType === 'judge'" v-model="examAnswers[String(q.id)]">
            <el-radio v-for="opt in q.options" :key="opt" :value="opt.split('.')[0].trim()">{{ opt }}</el-radio>
          </el-radio-group>

          <el-checkbox-group v-else-if="q.questionType === 'multiple'" v-model="multiAnswers[String(q.id)]">
            <el-checkbox v-for="opt in q.options" :key="opt" :value="opt.split('.')[0].trim()">{{ opt }}</el-checkbox>
          </el-checkbox-group>

          <el-input v-else-if="q.questionType === 'fill'" v-model="examAnswers[String(q.id)]" placeholder="请输入填空答案" />
          <el-input v-else v-model="examAnswers[String(q.id)]" type="textarea" :rows="3" placeholder="请输入简答 / 实操思路" />

          <div v-if="activePaper.record?.status === 'graded'" style="margin-top: 6px; font-size: 12px; color: #059669">
            参考答案：{{ q.correctAnswer }} ｜ 解析：{{ q.analysis }}
          </div>
        </div>
      </div>
      <template #footer>
        <el-button @click="examDialog = false">关闭</el-button>
        <el-button v-if="!activePaper?.record || activePaper.record.status === 'unsubmitted'" type="primary" @click="submitExam">提交答卷</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.topic-card {
  border: 1px solid var(--border-color);
  border-radius: 8px;
  padding: 12px;
  margin-bottom: 12px;
}
</style>
