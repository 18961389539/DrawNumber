<script setup lang="ts">
import { computed, ref } from 'vue'

const props = defineProps<{
  modelValue: boolean
  work: any | null
}>()

const emit = defineEmits<{
  (e: 'update:modelValue', v: boolean): void
}>()

const viewMode = ref<'split' | 'original' | 'annotated'>('split')

const origSrc = computed(() => props.work?.previewImageUrl || props.work?.fileUrl || '')
const annoSrc = computed(() => props.work?.annotationImageDataUrl || '')
const hasBoth = computed(() => !!origSrc.value && !!annoSrc.value)
const previewList = computed(() => [origSrc.value, annoSrc.value].filter(Boolean))

function typeLabel(t: string) {
  return t === 'game_art' ? '游戏美术' : t === 'film_animation' ? '影视动画' : '实训作业'
}
</script>

<template>
  <el-dialog
    :model-value="modelValue"
    :title="work ? `作品详情与批注对比：${work.title}` : '作品详情'"
    width="min(94vw, 880px)"
    @update:model-value="(v: boolean) => emit('update:modelValue', v)"
  >
    <div v-if="work">
      <div class="flex-between" style="margin-bottom: 12px">
        <div style="display: flex; gap: 8px; flex-wrap: wrap; align-items: center">
          <el-tag size="small" :type="work.submissionType === 'homework' ? 'info' : 'danger'">{{ typeLabel(work.submissionType) }}</el-tag>
          <el-tag size="small" type="primary">版本 v{{ work.version || 1 }}</el-tag>
          <el-tag size="small" :type="work.status === 'graded' ? 'success' : 'warning'">
            {{ work.score != null ? `得分 ${work.score} 分` : '待批改' }}
          </el-tag>
        </div>
        <el-radio-group v-if="hasBoth" v-model="viewMode" size="small">
          <el-radio-button value="split">双图并排对比</el-radio-button>
          <el-radio-button value="original">仅看原图</el-radio-button>
          <el-radio-button value="annotated">仅看批注图</el-radio-button>
        </el-radio-group>
      </div>

      <el-row :gutter="14">
        <el-col v-if="origSrc && viewMode !== 'annotated'" :xs="24" :md="hasBoth && viewMode === 'split' ? 12 : 24" style="margin-bottom: 12px">
          <div class="compare-box">
            <div class="compare-title">学生提交原稿</div>
            <el-image :src="origSrc" :preview-src-list="previewList" :initial-index="0" preview-teleported fit="contain" class="compare-img" />
          </div>
        </el-col>
        <el-col v-if="annoSrc && viewMode !== 'original'" :xs="24" :md="hasBoth && viewMode === 'split' ? 12 : 24" style="margin-bottom: 12px">
          <div class="compare-box">
            <div class="compare-title" style="color: var(--brand)">教师圈点批注图</div>
            <el-image :src="annoSrc" :preview-src-list="previewList" :initial-index="previewList.length - 1" preview-teleported fit="contain" class="compare-img" />
          </div>
        </el-col>
      </el-row>

      <div v-if="!origSrc && !annoSrc" class="subtle-box" style="text-align: center; color: var(--text-sub); margin-bottom: 12px">
        当前作业未附带预览图像（附件：{{ work.fileName || '无' }}）
      </div>

      <div class="subtle-box" style="margin-bottom: 10px">
        <div style="font-size: 13px; margin-bottom: 4px"><strong>作品说明：</strong>{{ work.description || '—' }}</div>
        <div style="font-size: 13px; color: var(--surface-success-text)"><strong>教师评价：</strong>{{ work.teacherFeedback || '教师尚未填写评价' }}</div>
      </div>

      <div v-if="work.appointments?.length" class="info-callout">
        <strong>预约反馈记录：</strong>
        <div v-for="a in work.appointments" :key="a.id" style="margin-top: 4px">
          时段 {{ a.preferredTime }} ｜ 状态：{{ a.status === 'completed' ? '已完成' : a.status === 'confirmed' ? '已确认' : '待确认' }}
          <span v-if="a.feedbackConclusion"> ｜ 结论：{{ a.feedbackConclusion }}</span>
        </div>
      </div>
    </div>
  </el-dialog>
</template>

<style scoped>
.compare-box {
  border: 1px solid var(--border-color);
  border-radius: 10px;
  overflow: hidden;
  background: var(--bg-subtle);
}
.compare-title {
  padding: 6px 12px;
  font-size: 12px;
  font-weight: 700;
  border-bottom: 1px solid var(--border-color);
}
.compare-img {
  width: 100%;
  height: 280px;
  display: block;
}
</style>
