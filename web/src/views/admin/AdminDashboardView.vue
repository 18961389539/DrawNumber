<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import echarts from '../../utils/echarts'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import { useUiStore } from '../../stores/ui'

const auth = useAuthStore()
const ui = useUiStore()
const activeTab = ref('bigdata')
let chartObserver: ResizeObserver | null = null

function observeChart(el: HTMLElement | null) {
  if (!el) return
  if (!chartObserver) {
    chartObserver = new ResizeObserver((entries) => {
      for (const entry of entries) {
        const inst = echarts.getInstanceByDom(entry.target as HTMLElement)
        inst?.resize()
      }
    })
  }
  chartObserver.observe(el)
}

// 1. 大数据分析功能
const dimension = ref('this_week')
const dashData = ref<any>(null)
const trendChartRef = ref<HTMLElement | null>(null)
const rankChartRef = ref<HTMLElement | null>(null)

// 2. 管理中心面板
const overview = ref<any>(null)
const noticeForm = ref({ title: '', content: '', noticeType: 'upgrade' })

// 3. 教务管理 (admin)
const students = ref<any[]>([])
const departments = ref<any[]>([])
const stuKeyword = ref('')
const addStuVisible = ref(false)
const addStuForm = ref({ email: '', displayName: '', password: '', confirmPassword: '', studentPermission: '标准实训权限', departmentId: 1 })
const importVisible = ref(false)
const conflictStrategy = ref('skip')
const importFile = ref<File | null>(null)
const importResult = ref<any>(null)
const resetPwdVisible = ref(false)
const resetTarget = ref<any>(null)
const newPassword = ref('Student123!')

// 4. 运维数据统计
const opsRange = ref('this_month')
const opsMetricType = ref('all')
const customDates = ref<[string, string] | null>(null)
const opsData = ref<any>(null)
const opsChartRef = ref<HTMLElement | null>(null)

async function loadBigData() {
  const { data } = await http.get('/analytics/dashboard', { params: { dimension: dimension.value } })
  dashData.value = data
  await nextTick()
  renderBigDataCharts()
}

function renderBigDataCharts() {
  if (!dashData.value) return
  const txtColor = ui.darkStudio ? '#cbd5e1' : '#334155'
  const lineColor = ui.darkStudio ? '#323746' : '#e2e8f0'
  if (trendChartRef.value) {
    observeChart(trendChartRef.value)
    const chart = echarts.getInstanceByDom(trendChartRef.value) || echarts.init(trendChartRef.value)
    const dates = dashData.value.trend.map((x: any) => x.statDate)
    chart.setOption({
      tooltip: { trigger: 'axis' },
      legend: { data: ['登录人数', '学习人数', '线上学习时长(分钟)'], textStyle: { color: txtColor } },
      grid: { left: 45, right: 55, bottom: 28, top: 38 },
      xAxis: { type: 'category', data: dates, axisLabel: { color: txtColor }, axisLine: { lineStyle: { color: lineColor } } },
      yAxis: [
        { type: 'value', name: '人数', axisLabel: { color: txtColor }, splitLine: { lineStyle: { color: lineColor } } },
        { type: 'value', name: '分钟', axisLabel: { color: txtColor }, splitLine: { show: false } },
      ],
      series: [
        { name: '登录人数', type: 'line', smooth: true, data: dashData.value.trend.map((x: any) => x.loginCount) },
        { name: '学习人数', type: 'line', smooth: true, data: dashData.value.trend.map((x: any) => x.activeLearnerCount) },
        { name: '线上学习时长(分钟)', type: 'bar', yAxisIndex: 1, itemStyle: { opacity: 0.45 }, data: dashData.value.trend.map((x: any) => x.onlineDurationMinutes) },
      ],
    }, true)
  }
  if (rankChartRef.value) {
    observeChart(rankChartRef.value)
    const chart = echarts.getInstanceByDom(rankChartRef.value) || echarts.init(rankChartRef.value)
    const depts = dashData.value.deptRanking
    chart.setOption({
      tooltip: { trigger: 'axis' },
      grid: { left: 110, right: 30, bottom: 25, top: 20 },
      xAxis: { type: 'value', name: '分钟', axisLabel: { color: txtColor }, splitLine: { lineStyle: { color: lineColor } } },
      yAxis: { type: 'category', data: depts.map((d: any) => d.departmentName).reverse(), axisLabel: { color: txtColor } },
      series: [
        {
          name: '部门学习时长',
          type: 'bar',
          data: depts.map((d: any) => d.totalDurationMinutes).reverse(),
          itemStyle: { color: '#3b82f6', borderRadius: [0, 6, 6, 0] },
        },
      ],
    }, true)
  }
}

async function loadOverview() {
  const { data } = await http.get('/admin/overview')
  overview.value = data
}

async function loadStudents() {
  if (!auth.isAdmin) return
  const { data } = await http.get('/admin/students', { params: { keyword: stuKeyword.value } })
  students.value = data.students
  departments.value = data.departments
}

async function loadOpsStats() {
  if (!auth.isAdmin) return
  const params: any = { range: opsRange.value }
  if (opsRange.value === 'custom' && customDates.value) {
    params.startDate = customDates.value[0]
    params.endDate = customDates.value[1]
  }
  const { data } = await http.get('/admin/ops-stats', { params })
  opsData.value = data
  await nextTick()
  renderOpsChart()
}

function renderOpsChart() {
  if (!opsChartRef.value || !opsData.value) return
  observeChart(opsChartRef.value)
  const data = opsData.value
  const txtColor = ui.darkStudio ? '#cbd5e1' : '#334155'
  const lineColor = ui.darkStudio ? '#323746' : '#e2e8f0'
  const chart = echarts.getInstanceByDom(opsChartRef.value) || echarts.init(opsChartRef.value)
  const allSeries = [
    { key: 'login', name: '登录人数', type: 'line', smooth: true, data: data.items.map((x: any) => x.loginCount) },
    { key: 'active', name: '学习人数', type: 'line', smooth: true, data: data.items.map((x: any) => x.activeLearnerCount) },
    { key: 'duration', name: '线上时长(分钟)', type: 'line', smooth: true, yAxisIndex: opsMetricType.value === 'all' ? 1 : 0, data: data.items.map((x: any) => x.onlineDurationMinutes) },
  ]
  const visibleSeries = opsMetricType.value === 'all' ? allSeries : allSeries.filter((s) => s.key === opsMetricType.value)
  chart.setOption({
    tooltip: { trigger: 'axis' },
    legend: { data: visibleSeries.map((s) => s.name), textStyle: { color: txtColor } },
    grid: { left: 45, right: 55, bottom: 28, top: 38 },
    xAxis: { type: 'category', data: data.items.map((x: any) => x.statDate), axisLabel: { color: txtColor }, axisLine: { lineStyle: { color: lineColor } } },
    yAxis: opsMetricType.value === 'all'
      ? [{ type: 'value', axisLabel: { color: txtColor }, splitLine: { lineStyle: { color: lineColor } } }, { type: 'value', axisLabel: { color: txtColor }, splitLine: { show: false } }]
      : [{ type: 'value', axisLabel: { color: txtColor }, splitLine: { lineStyle: { color: lineColor } } }],
    series: visibleSeries,
  }, true)
}

watch(() => ui.darkStudio, () => {
  renderBigDataCharts()
  renderOpsChart()
})

onMounted(async () => {
  await Promise.all([loadBigData(), loadOverview(), loadStudents(), loadOpsStats()])
})

onBeforeUnmount(() => {
  chartObserver?.disconnect()
  chartObserver = null
})

watch(activeTab, async (val) => {
  await nextTick()
  if (val === 'bigdata') renderBigDataCharts()
  if (val === 'ops') await loadOpsStats()
})

async function createNotice() {
  if (!noticeForm.value.title.trim()) return ElMessage.warning('请输入公告标题')
  await http.post('/admin/notices', noticeForm.value)
  ElMessage.success('公告已发布')
  noticeForm.value.title = ''
  noticeForm.value.content = ''
  await loadOverview()
}

async function deleteNotice(id: number) {
  await http.delete(`/admin/notices/${id}`)
  ElMessage.success('公告已删除')
  await loadOverview()
}

async function addStudent() {
  await http.post('/admin/students', addStuForm.value)
  ElMessage.success('新学生已添加')
  addStuVisible.value = false
  addStuForm.value = { email: '', displayName: '', password: '', confirmPassword: '', studentPermission: '标准实训权限', departmentId: 1 }
  await loadStudents()
}

async function downloadTemplate() {
  const res = await http.get('/admin/students/import-template', { responseType: 'blob' })
  const url = URL.createObjectURL(res.data)
  const a = document.createElement('a')
  a.href = url
  a.download = '学生批量导入实例模板.xlsx'
  a.click()
  URL.revokeObjectURL(url)
}

async function submitBatchImport() {
  if (!importFile.value) return ElMessage.warning('请选择 Excel (.xlsx) 文件')
  const fd = new FormData()
  fd.append('file', importFile.value)
  fd.append('conflictStrategy', conflictStrategy.value)
  const { data } = await http.post('/admin/students/batch-import', fd)
  importResult.value = data
  ElMessage.success(`导入完成：新增 ${data.createdCount}，更新 ${data.updatedCount}，跳过 ${data.skippedCount}`)
  await loadStudents()
}

async function uploadStudentAvatar(stuId: number, ev: Event) {
  const file = (ev.target as HTMLInputElement).files?.[0]
  if (!file) return
  const fd = new FormData()
  fd.append('file', file)
  await http.post(`/admin/students/${stuId}/avatar`, fd)
  ElMessage.success('学生头像修改成功')
  await loadStudents()
}

async function submitResetPassword() {
  await http.post(`/admin/students/${resetTarget.value.id}/reset-password`, { newPassword: newPassword.value })
  ElMessage.success('已重置学生密码')
  resetPwdVisible.value = false
}

async function exportOpsExcel() {
  const params: any = { range: opsRange.value }
  if (opsRange.value === 'custom' && customDates.value) {
    params.startDate = customDates.value[0]
    params.endDate = customDates.value[1]
  }
  const res = await http.get('/admin/ops-stats/export', { params, responseType: 'blob' })
  const url = URL.createObjectURL(res.data)
  const a = document.createElement('a')
  a.href = url
  a.download = `运维数据统计明细_${opsRange.value}.xlsx`
  a.click()
  URL.revokeObjectURL(url)
}
</script>

<template>
  <div class="page-container">
    <div class="section-card flex-between">
      <div>
        <el-tag size="small" type="danger">平台后台管理与大数据分析</el-tag>
        <h2 style="margin: 6px 0 0">管理中心面板 · 教务管理 · 大数据驾驶舱</h2>
      </div>
      <el-tag v-if="!auth.isAdmin" type="warning">当前为教师视角：可查看大数据看板；教务与运维操作请切换 admin 账号</el-tag>
    </div>

    <div class="section-card">
      <el-tabs v-model="activeTab">
        <!-- 1. [大数据分析功能] -->
        <el-tab-pane :label="ui.specBadgeMode ? '[大数据分析功能] 驾驶舱' : '大数据驾驶舱'" name="bigdata">
          <template v-if="dashData">
            <el-row :gutter="12" style="margin-bottom: 16px">
              <el-col :xs="12" :sm="8" :md="4">
                <div class="kpi-card">
                  <div class="kpi-val">{{ dashData.kpis.userTotal }}</div>
                  <div class="kpi-name">平台用户总数</div>
                  <div class="kpi-pills"><span class="kpi-pill">含学生与教职工</span></div>
                </div>
              </el-col>
              <el-col :xs="12" :sm="8" :md="4">
                <div class="kpi-card">
                  <div class="kpi-val">{{ dashData.kpis.teacherTotal }}</div>
                  <div class="kpi-name">讲师总数</div>
                  <div class="kpi-pills"><span class="kpi-pill">实训导师团队</span></div>
                </div>
              </el-col>
              <el-col :xs="12" :sm="8" :md="4">
                <div class="kpi-card">
                  <div class="kpi-val">{{ dashData.kpis.courseTotal }}</div>
                  <div class="kpi-name">课程总数</div>
                  <div class="kpi-pills">
                    <span class="kpi-pill">线上 {{ dashData.kpis.onlineCourseCount }}</span>
                    <span class="kpi-pill">线下 {{ dashData.kpis.offlineCourseCount }}</span>
                  </div>
                </div>
              </el-col>
              <el-col :xs="12" :sm="8" :md="4">
                <div class="kpi-card">
                  <div class="kpi-val">{{ dashData.kpis.trainingTotal }}</div>
                  <div class="kpi-name">培训总数</div>
                  <div class="kpi-pills">
                    <span class="kpi-pill">项目 {{ dashData.kpis.trainingProjectCount }}</span>
                    <span class="kpi-pill">开班 {{ dashData.kpis.offlineClassCount }}</span>
                  </div>
                </div>
              </el-col>
              <el-col :xs="12" :sm="8" :md="4">
                <div class="kpi-card">
                  <div class="kpi-val">{{ dashData.kpis.examTotal }}</div>
                  <div class="kpi-name">考试总数</div>
                  <div class="kpi-pills">
                    <span class="kpi-pill">专项 {{ dashData.kpis.specialExamCount }}</span>
                    <span class="kpi-pill">线上 {{ dashData.kpis.offlineOnlineExamCount + dashData.kpis.trainingExamCount }}</span>
                  </div>
                </div>
              </el-col>
              <el-col :xs="12" :sm="8" :md="4">
                <div class="kpi-card">
                  <div class="kpi-val">{{ dashData.kpis.activityTotal }}</div>
                  <div class="kpi-name">活动总数</div>
                  <div class="kpi-pills"><span class="kpi-pill">动态与直播</span></div>
                </div>
              </el-col>
            </el-row>

            <div class="flex-between" style="margin-bottom: 10px">
              <h3 style="margin: 0">学习趋势图（登录人数 / 学习人数 / 线上学习时长）</h3>
              <el-radio-group v-model="dimension" size="small" @change="loadBigData">
                <el-radio-button value="this_week">本周</el-radio-button>
                <el-radio-button value="last_week">上周</el-radio-button>
                <el-radio-button value="this_month">本月</el-radio-button>
                <el-radio-button value="last_month">上月</el-radio-button>
              </el-radio-group>
            </div>
            <div ref="trendChartRef" style="width: 100%; height: 300px; margin-bottom: 18px" />

            <el-row :gutter="16">
              <el-col :xs="24" :md="12">
                <h4 style="margin: 0 0 8px">个人学习时长排行榜</h4>
                <el-table :data="dashData.personalRanking" size="small" stripe>
                  <el-table-column type="index" label="排名" width="60" />
                  <el-table-column prop="name" label="学生名" />
                  <el-table-column prop="departmentName" label="所属部门" />
                  <el-table-column prop="durationMinutes" label="学习时长(分钟)" width="130" />
                </el-table>
              </el-col>
              <el-col :xs="24" :md="12">
                <h4 style="margin: 0 0 8px">部门学习时长排行榜</h4>
                <div ref="rankChartRef" style="width: 100%; height: 240px" />
              </el-col>
            </el-row>
          </template>
        </el-tab-pane>

        <!-- 2. 管理中心面板：[公告] & [数据统计] -->
        <el-tab-pane :label="ui.label('管理中心面板（[公告] / 在线统计）', '管理中心与公告')" name="panel">
          <template v-if="overview">
            <el-row :gutter="14" style="margin-bottom: 16px">
              <el-col :xs="8">
                <div class="kpi-card">
                  <div class="kpi-val">{{ overview.currentOnlineCount }}</div>
                  <div class="kpi-name">当前在线人数</div>
                </div>
              </el-col>
              <el-col :xs="8">
                <div class="kpi-card">
                  <div class="kpi-val">{{ overview.todayLoginCount }}</div>
                  <div class="kpi-name">今日登录人数</div>
                </div>
              </el-col>
              <el-col :xs="8">
                <div class="kpi-card">
                  <div class="kpi-val">{{ overview.yesterdayLoginCount }}</div>
                  <div class="kpi-name">昨日登录人数</div>
                </div>
              </el-col>
            </el-row>

            <el-row :gutter="16">
              <el-col :xs="24" :md="12">
                <h4>{{ ui.label('[公告] 管理', '公告管理') }}</h4>
                <div v-if="auth.isAdmin" class="subtle-box" style="margin-bottom: 12px">
                  <el-input v-model="noticeForm.title" placeholder="公告 / 升级信息标题" style="margin-bottom: 8px" />
                  <el-input v-model="noticeForm.content" type="textarea" :rows="2" placeholder="内容说明" style="margin-bottom: 8px" />
                  <el-button type="primary" size="small" @click="createNotice">发布公告</el-button>
                </div>
                <div v-for="n in overview.notices" :key="n.id" class="flex-between" style="padding: 8px 0; border-bottom: 1px dashed var(--border-color)">
                  <div>
                    <strong>{{ n.title }}</strong>
                    <div style="font-size: 12px; color: var(--text-sub)">{{ n.content }}</div>
                  </div>
                  <el-button v-if="auth.isAdmin" size="small" type="danger" text @click="deleteNotice(n.id)">删除</el-button>
                </div>
              </el-col>

              <el-col :xs="24" :md="12">
                <h4>近期在线与登录历史明细</h4>
                <el-table :data="overview.history" size="small" stripe max-height="320">
                  <el-table-column prop="statDate" label="日期" width="110" />
                  <el-table-column prop="loginCount" label="登录人数" />
                  <el-table-column prop="activeLearnerCount" label="学习人数" />
                  <el-table-column prop="onlineDurationMinutes" label="时长(分钟)" />
                </el-table>
              </el-col>
            </el-row>
          </template>
        </el-tab-pane>

        <!-- 3. 教务管理 -->
        <el-tab-pane v-if="auth.isAdmin" label="教务管理（添加/Excel批量导入/头像/改密）" name="students">
          <div class="flex-between" style="margin-bottom: 12px">
            <div style="display: flex; gap: 8px">
              <el-input v-model="stuKeyword" placeholder="搜索学生名 / 邮箱" clearable style="width: 220px" />
              <el-button @click="loadStudents">查询</el-button>
            </div>
            <div style="display: flex; gap: 8px; flex-wrap: wrap">
              <el-button type="primary" @click="addStuVisible = true">{{ ui.label('[添加新学生]') }}</el-button>
              <el-button type="success" @click="importVisible = true">{{ ui.label('[批量导入] (Excel)', 'Excel 批量导入') }}</el-button>
            </div>
          </div>

          <el-table :data="students" stripe class="desktop-table-only">
            <el-table-column label="头像" width="70">
              <template #default="{ row }">
                <el-avatar :size="36" :src="row.avatarUrl || undefined">{{ row.displayName.slice(0, 1) }}</el-avatar>
              </template>
            </el-table-column>
            <el-table-column prop="displayName" label="学生名" width="120" />
            <el-table-column prop="email" label="邮箱地址" min-width="200" />
            <el-table-column prop="departmentName" label="部门" width="140" />
            <el-table-column prop="studentPermission" label="学生权限" width="130" />
            <el-table-column label="超管操作" width="260" fixed="right">
              <template #default="{ row }">
                <label class="el-button el-button--small el-button--primary is-plain" style="cursor: pointer; margin-right: 8px">
                  {{ ui.label('[修改学生头像]') }}
                  <input type="file" accept=".jpg,.jpeg,.gif,.png" style="display: none" @change="(e) => uploadStudentAvatar(row.id, e)" />
                </label>
                <el-button size="small" type="warning" plain @click="resetTarget = row; resetPwdVisible = true">{{ ui.label('[修改密码]') }}</el-button>
              </template>
            </el-table-column>
          </el-table>

          <div class="mobile-cards-only">
            <div v-for="row in students" :key="row.id" class="subtle-box">
              <div style="display: flex; align-items: center; gap: 10px; margin-bottom: 8px">
                <el-avatar :size="36" :src="row.avatarUrl || undefined">{{ row.displayName.slice(0, 1) }}</el-avatar>
                <div>
                  <div style="font-weight: 700; font-size: 14px">{{ row.displayName }} <el-tag size="small">{{ row.studentPermission }}</el-tag></div>
                  <div style="font-size: 12px; color: var(--text-sub)">{{ row.email }} · {{ row.departmentName }}</div>
                </div>
              </div>
              <div style="display: flex; gap: 8px">
                <label class="el-button el-button--small el-button--primary is-plain" style="cursor: pointer; flex: 1">
                  {{ ui.label('[修改学生头像]') }}
                  <input type="file" accept=".jpg,.jpeg,.gif,.png" style="display: none" @change="(e) => uploadStudentAvatar(row.id, e)" />
                </label>
                <el-button size="small" type="warning" plain style="flex: 1" @click="resetTarget = row; resetPwdVisible = true">{{ ui.label('[修改密码]') }}</el-button>
              </div>
            </div>
          </div>
        </el-tab-pane>

        <!-- 4. 数据统计（运维查询） -->
        <el-tab-pane v-if="auth.isAdmin" :label="ui.label('数据统计（[数据统计查询] / 趋势 / 明细）', '运维数据统计')" name="ops">
          <div class="flex-between" style="margin-bottom: 12px">
            <div style="display: flex; gap: 8px; flex-wrap: wrap; align-items: center">
              <el-radio-group v-model="opsRange" size="small" @change="loadOpsStats">
                <el-radio-button value="this_month">本月</el-radio-button>
                <el-radio-button value="last_month">上月</el-radio-button>
                <el-radio-button value="last_3_months">近三月</el-radio-button>
                <el-radio-button value="custom">指定起止时间</el-radio-button>
              </el-radio-group>
              <el-date-picker
                v-if="opsRange === 'custom'"
                v-model="customDates"
                type="daterange"
                value-format="YYYY-MM-DD"
                size="small"
                @change="loadOpsStats"
              />
              <el-select v-model="opsMetricType" size="small" style="width: 150px" @change="renderOpsChart">
                <el-option label="数据类型：全部" value="all" />
                <el-option label="数据类型：登录人数" value="login" />
                <el-option label="数据类型：学习人数" value="active" />
                <el-option label="数据类型：线上时长" value="duration" />
              </el-select>
            </div>
            <el-button type="primary" size="small" @click="exportOpsExcel">导出统计明细 (.xlsx)</el-button>
          </div>

          <div ref="opsChartRef" style="width: 100%; height: 280px; margin-bottom: 16px" />

          <h4 style="margin: 0 0 8px">{{ ui.label('[数据统计——明细]', '数据统计明细') }}</h4>
          <el-table v-if="opsData" :data="opsData.items" size="small" stripe max-height="300">
            <el-table-column prop="statDate" label="统计日期" width="120" />
            <el-table-column prop="loginCount" label="登录人数" />
            <el-table-column prop="activeLearnerCount" label="学习人数" />
            <el-table-column prop="onlineDurationMinutes" label="线上学习时长(分钟)" />
            <el-table-column prop="examCount" label="考试数" />
            <el-table-column prop="activityCount" label="活动数" />
          </el-table>
        </el-tab-pane>
      </el-tabs>
    </div>

    <!-- [添加新学生] -->
    <el-dialog v-model="addStuVisible" :title="ui.label('[添加新学生]')" width="min(94vw, 460px)">
      <el-form label-position="top">
        <el-form-item label="邮箱地址"><el-input v-model="addStuForm.email" placeholder="例如 stu@school.edu.cn" /></el-form-item>
        <el-form-item label="学生名"><el-input v-model="addStuForm.displayName" /></el-form-item>
        <el-form-item label="密码"><el-input v-model="addStuForm.password" type="password" show-password /></el-form-item>
        <el-form-item label="确认密码"><el-input v-model="addStuForm.confirmPassword" type="password" show-password /></el-form-item>
        <el-form-item label="学生权限">
          <el-select v-model="addStuForm.studentPermission" style="width: 100%">
            <el-option label="标准实训权限" value="标准实训权限" />
            <el-option label="高级实训权限" value="高级实训权限" />
            <el-option label="旁听权限" value="旁听权限" />
          </el-select>
        </el-form-item>
        <el-form-item label="所属部门">
          <el-select v-model="addStuForm.departmentId" style="width: 100%">
            <el-option v-for="d in departments" :key="d.id" :label="d.name" :value="d.id" />
          </el-select>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="addStuVisible = false">取消</el-button>
        <el-button type="primary" @click="addStudent">确认添加</el-button>
      </template>
    </el-dialog>

    <!-- [批量导入] -->
    <el-dialog v-model="importVisible" :title="ui.label('[批量导入] Excel 学生信息', 'Excel 批量导入学生信息')" width="min(94vw, 520px)">
      <div style="margin-bottom: 12px">
        <el-button size="small" type="primary" plain @click="downloadTemplate">下载标准 Excel 实例模板与说明</el-button>
      </div>
      <el-form label-position="top">
        <el-form-item label="遇到系统已存在的学生时的处理策略">
          <el-radio-group v-model="conflictStrategy">
            <el-radio value="skip">忽略跳过</el-radio>
            <el-radio value="overwrite">覆盖更新</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="选择 Excel 文件 (.xlsx)">
          <input type="file" accept=".xlsx" @change="(e: any) => (importFile = e.target.files?.[0] || null)" />
        </el-form-item>
      </el-form>
      <div v-if="importResult" class="success-callout">
        导入结果：新增 <strong>{{ importResult.createdCount }}</strong> 条，覆盖更新 <strong>{{ importResult.updatedCount }}</strong> 条，忽略跳过 <strong>{{ importResult.skippedCount }}</strong> 条。
      </div>
      <template #footer>
        <el-button @click="importVisible = false">关闭</el-button>
        <el-button type="success" @click="submitBatchImport">开始导入</el-button>
      </template>
    </el-dialog>

    <!-- [修改密码] -->
    <el-dialog v-model="resetPwdVisible" :title="`${ui.label('[修改密码]')} - ${resetTarget?.displayName || ''}`" width="min(94vw, 400px)">
      <el-input v-model="newPassword" type="password" show-password placeholder="请输入重置后的新密码" />
      <template #footer>
        <el-button @click="resetPwdVisible = false">取消</el-button>
        <el-button type="primary" @click="submitResetPassword">确认重置</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.kpi-card {
  background: var(--bg-subtle);
  border: 1px solid var(--border-color);
  border-radius: 10px;
  padding: 12px;
  text-align: center;
  margin-bottom: 8px;
  min-height: 98px;
  display: flex;
  flex-direction: column;
  justify-content: center;
}
.kpi-val {
  font-size: 24px;
  font-weight: 700;
  color: var(--brand);
}
.kpi-name {
  font-size: 13px;
  font-weight: 600;
  color: var(--text-main);
  margin-top: 3px;
}
.kpi-pills {
  display: flex;
  justify-content: center;
  gap: 6px;
  margin-top: 6px;
  flex-wrap: wrap;
}
.kpi-pill {
  font-size: 11px;
  color: var(--text-sub);
  background: var(--bg-card);
  border: 1px solid var(--border-color);
  padding: 1px 6px;
  border-radius: 10px;
}
</style>
