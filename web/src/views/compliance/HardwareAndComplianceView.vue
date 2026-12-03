<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import { useUiStore } from '../../stores/ui'
import PageHeader from '../../components/PageHeader.vue'

const ui = useUiStore()
const auth = useAuthStore()
const router = useRouter()
const devices = ref<any[]>([])
const compliance = ref<any>(null)

// Simulated XP-Pen tablet live test canvas
const simCanvas = ref<HTMLCanvasElement | null>(null)
const drawing = ref(false)
const simTouched = ref(false)
const eraserMode = ref(false)
const hud = ref({ pressureLevel: 4096, tiltDeg: 0, reportRate: 300, activeShortcut: '笔刷大小调整' })

onMounted(async () => {
  const [dRes, cRes] = await Promise.all([http.get('/hardware/devices'), http.get('/hardware/compliance')])
  devices.value = dRes.data
  compliance.value = cRes.data
})

async function switchChannel(dev: any, channel: string) {
  await http.put(`/hardware/devices/${dev.kitIndex}`, { activeChannel: channel })
  dev.activeChannel = channel
  ElMessage.success(`已将实训包 #${dev.kitIndex} 切换至 ${channel.toUpperCase()} 频道`)
}

function getPt(ev: PointerEvent) {
  const cvs = simCanvas.value!
  const r = cvs.getBoundingClientRect()
  return { x: ((ev.clientX - r.left) / r.width) * cvs.width, y: ((ev.clientY - r.top) / r.height) * cvs.height }
}

function startSimDraw(ev: PointerEvent) {
  drawing.value = true
  simTouched.value = true
  const ctx = simCanvas.value!.getContext('2d')!
  const pt = getPt(ev)
  ctx.beginPath()
  ctx.moveTo(pt.x, pt.y)
}

function moveSimDraw(ev: PointerEvent) {
  const rawP = ev.pressure > 0 && ev.pressure !== 0.5 ? ev.pressure : 0.45 + Math.abs(Math.sin(ev.clientX * 0.04)) * 0.5
  const tilt = ev.tiltX ? ev.tiltX : Math.round(Math.sin(ev.clientY * 0.03) * 45)
  hud.value = {
    pressureLevel: Math.round(rawP * 8192),
    tiltDeg: Math.max(-60, Math.min(60, tilt)),
    reportRate: 300 + Math.floor(Math.random() * 16),
    activeShortcut: eraserMode.value ? '物理橡皮擦模式' : '侧锋笔刷绘制',
  }
  if (!drawing.value) return
  const ctx = simCanvas.value!.getContext('2d')!
  const pt = getPt(ev)
  ctx.strokeStyle = eraserMode.value ? (ui.darkStudio ? '#1f222c' : '#ffffff') : '#3b82f6'
  ctx.lineWidth = eraserMode.value ? 18 : Math.max(1.5, rawP * 14)
  ctx.lineCap = 'round'
  ctx.lineTo(pt.x, pt.y)
  ctx.stroke()
}

function endSimDraw() {
  drawing.value = false
}

function clearSimCanvas() {
  const cvs = simCanvas.value!
  cvs.getContext('2d')!.clearRect(0, 0, cvs.width, cvs.height)
  simTouched.value = false
}

const checklist = [
  { mod: '平台前台：[学习中心] / [手机端] / 注册与个人主页', path: '/mobile' },
  { mod: '录播专区：在学课程 5 模块 & 课程学习界面 6 模块', path: '/courses/9' },
  { mod: '学生端：[我的课程]、小组讨论 4 视图、[我的考试] 三态', path: '/student' },
  { mod: '教师端：[在教课程列表]、[创建/预览/发布]、[课程文件]、[题目管理]', path: '/teacher' },
  { mod: '作品反馈：[游戏美术、影视动画类反馈机制] Canvas批注与预约反馈', path: '/teacher' },
  { mod: '后台与大数据：管理中心、教务 Excel 批量导入、趋势统计与排行榜', path: '/admin' },
  { mod: '学生档案：[学生档案功能] 与五维教学评估 PDF 报告导出', path: '/archive' },
]
</script>

<template>
  <div class="page-container">
    <PageHeader
      title="XP-Pen Deco Pro MW Gen2 硬件模拟联调与软件验收台账"
      description="本模块提供硬件参数仿真测试画板、模拟软著信息与全功能闭环验收导航；开启「验收对照」后，各功能标题旁会显示标书原词角标，日常教学界面保持清洁文案。"
      spec="[硬件适配模拟 & 资质验收]"
    >
      <template #breadcrumb>
        <el-breadcrumb separator="/">
          <el-breadcrumb-item :to="{ path: '/' }">首页</el-breadcrumb-item>
          <el-breadcrumb-item>设备模拟与验收台账</el-breadcrumb-item>
        </el-breadcrumb>
      </template>
      <template #actions>
        <el-switch
          v-if="auth.isTeacherOrAdmin"
          :model-value="ui.specBadgeMode"
          active-text="验收对照"
          @change="ui.toggleSpecBadgeMode"
        />
      </template>
    </PageHeader>

    <el-row :gutter="16">
      <el-col :xs="24" :lg="13">
        <div class="section-card">
          <div class="flex-between" style="margin-bottom: 10px">
            <h3 style="margin: 0">数位板压感 / ±60° 侧锋倾模拟测试画板</h3>
            <div style="display: flex; gap: 8px">
              <el-button size="small" :type="eraserMode ? 'warning' : ''" @click="eraserMode = !eraserMode">
                {{ eraserMode ? '当前：物理橡皮擦' : '切换物理橡皮擦' }}
              </el-button>
              <el-button size="small" @click="clearSimCanvas">清空画布</el-button>
            </div>
          </div>

          <div class="hud-bar">
            <span>压感输出：<strong>{{ hud.pressureLevel }}</strong> / 8,192 级（32K采样）</span>
            <span>侧锋倾斜：<strong>{{ hud.tiltDeg }}°</strong>（±60°）</span>
            <span>报点率：<strong>{{ hud.reportRate }} rps</strong></span>
            <span>感应区：<strong>≥ 260×140 mm</strong></span>
          </div>
          <div style="padding: 6px 12px; background: var(--bg-subtle); border-inline: 1px solid var(--border-color); display: flex; align-items: center; gap: 10px">
            <span style="font-size: 12px; color: var(--text-sub); white-space: nowrap">实时压感曲线</span>
            <el-progress :percentage="Math.round((hud.pressureLevel / 8192) * 100)" :show-text="false" style="flex: 1" />
            <span style="font-size: 12px; color: var(--text-sub)">{{ hud.activeShortcut }}</span>
          </div>

          <div class="sim-canvas-wrap">
            <canvas
              ref="simCanvas"
              width="680"
              height="300"
              class="sim-canvas"
              @pointerdown="startSimDraw"
              @pointermove="moveSimDraw"
              @pointerup="endSimDraw"
              @pointerleave="endSimDraw"
            />
            <div v-if="!simTouched" class="sim-canvas-hint">
              <div class="sim-hint-title">在此区域书写或绘制</div>
              <div>支持 8,192 级压感、±60° 侧锋倾斜与物理橡皮擦模拟</div>
            </div>
          </div>

          <div style="margin-top: 10px; display: flex; gap: 6px; flex-wrap: wrap">
            <el-button v-for="k in ['切换显示映射', '调整笔刷大小', '开启精准模式', '启用径向菜单', '启用网格菜单']" :key="k" size="small" plain @click="hud.activeShortcut = k">
              快捷键：{{ k }}
            </el-button>
          </div>
        </div>
      </el-col>

      <el-col :xs="24" :lg="11">
        <div class="section-card">
          <h3 style="margin-top: 0">6 套实训包设备状态（模拟蓝牙 5.3 / USB 频道切换）</h3>
          <el-table :data="devices" size="small" stripe class="desktop-table-only">
            <el-table-column prop="kitIndex" label="包号" width="60" />
            <el-table-column prop="model" label="型号" min-width="140" />
            <el-table-column label="板/笔" width="80">
              <template #default="{ row }">{{ row.tabletCountPerKit }}/{{ row.penCountPerKit }}</template>
            </el-table-column>
            <el-table-column label="3连接频道切换" width="190">
              <template #default="{ row }">
                <el-radio-group :model-value="row.activeChannel" size="small" @change="(val: string) => switchChannel(row, val)">
                  <el-radio-button value="bt1">蓝牙1</el-radio-button>
                  <el-radio-button value="bt2">蓝牙2</el-radio-button>
                  <el-radio-button value="usb">USB</el-radio-button>
                </el-radio-group>
              </template>
            </el-table-column>
          </el-table>
          <div class="mobile-cards-only">
            <div v-for="row in devices" :key="row.kitIndex" class="subtle-box">
              <div class="flex-between" style="margin-bottom: 6px">
                <strong>实训包 {{ row.kitIndex }}</strong>
                <el-tag size="small">{{ row.tabletCountPerKit }} 板 / {{ row.penCountPerKit }} 笔</el-tag>
              </div>
              <div style="font-size: 12px; color: var(--text-sub); margin-bottom: 8px">{{ row.model }}</div>
              <el-radio-group :model-value="row.activeChannel" size="small" @change="(val: string) => switchChannel(row, val)">
                <el-radio-button value="bt1">蓝牙1</el-radio-button>
                <el-radio-button value="bt2">蓝牙2</el-radio-button>
                <el-radio-button value="usb">USB</el-radio-button>
              </el-radio-group>
            </div>
          </div>
        </div>
      </el-col>
    </el-row>

    <div class="section-card" v-if="compliance">
      <h3 style="margin-top: 0">5 处 ★ 计算机软件著作权登记证书（模拟响应台账）</h3>
      <el-table :data="compliance.copyrightCertificates" stripe class="desktop-table-only">
        <el-table-column prop="index" label="序号" width="65" />
        <el-table-column prop="scope" label="标书 ★ 要求模块" min-width="230" />
        <el-table-column prop="certNo" label="登记证书编号（模拟）" min-width="200" />
        <el-table-column prop="holder" label="软件全称（模拟）" min-width="220" />
        <el-table-column prop="status" label="核验提示" min-width="240" />
      </el-table>
      <div class="mobile-cards-only">
        <div v-for="cert in compliance.copyrightCertificates" :key="cert.index" class="subtle-box">
          <div style="font-weight: 700; font-size: 13px; margin-bottom: 6px">{{ cert.index }}. {{ cert.scope }}</div>
          <div class="cert-meta">
            <span>证书编号：<strong>{{ cert.certNo }}</strong></span>
            <span>软件全称：<strong>{{ cert.holder }}</strong></span>
          </div>
          <div class="cert-status">{{ cert.status }}</div>
        </div>
      </div>
    </div>

    <div class="section-card">
      <h3 style="margin-top: 0">标书软件闭环功能逐条验收直达</h3>
      <el-table :data="checklist" stripe>
        <el-table-column prop="mod" label="标书核心功能闭环项" />
        <el-table-column label="直达验证" width="140">
          <template #default="{ row }">
            <el-button type="primary" size="small" @click="router.push(row.path)">立即前往</el-button>
          </template>
        </el-table-column>
      </el-table>
    </div>
  </div>
</template>

<style scoped>
.hud-bar {
  display: flex;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
  background: #0f172a;
  color: #e2e8f0;
  padding: 8px 12px;
  border-radius: 8px 8px 0 0;
  font-size: 12px;
}
.sim-canvas-wrap {
  position: relative;
}
.sim-canvas {
  width: 100%;
  height: auto;
  border: 1px solid var(--border-color);
  border-radius: 0 0 8px 8px;
  background: var(--bg-card);
  cursor: crosshair;
  touch-action: none;
  display: block;
}
.sim-canvas-hint {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  padding: 24px;
  text-align: center;
  font-size: 13px;
  color: var(--text-sub);
  pointer-events: none;
}
.cert-meta {
  display: flex;
  flex-direction: column;
  gap: 4px;
  font-size: 12px;
  color: var(--text-sub);
}
.cert-meta strong {
  color: var(--text-main);
  font-weight: 500;
}
.cert-status {
  margin-top: 8px;
  padding-top: 8px;
  border-top: 1px dashed var(--border-color);
  font-size: 12px;
  color: var(--text-sub);
}
.sim-hint-title {
  font-size: 15px;
  font-weight: 600;
  color: var(--text-main);
}
</style>
