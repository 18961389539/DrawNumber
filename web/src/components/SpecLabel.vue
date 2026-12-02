<script setup lang="ts">
import { useUiStore } from '../stores/ui'

defineProps<{
  label: string
  spec: string
}>()

const ui = useUiStore()
</script>

<template>
  <span class="spec-wrap">
    <span>{{ label }}</span>
    <el-tag v-if="ui.specBadgeMode" size="small" type="info" effect="plain" class="spec-pill">{{ spec }}</el-tag>
  </span>
</template>

<style scoped>
.spec-wrap {
  display: inline-flex;
  align-items: center;
  gap: 5px;
}
.spec-pill {
  font-size: 11px;
  height: 18px;
  line-height: 16px;
  padding: 0 5px;
}
</style>
