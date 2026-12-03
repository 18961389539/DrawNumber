<script setup lang="ts">
import SpecLabel from './SpecLabel.vue'

defineProps<{
  title: string
  description?: string
  spec?: string
}>()
</script>

<template>
  <div class="page-header section-card">
    <div class="page-header-main">
      <slot name="breadcrumb" />
      <div class="page-header-title">
        <h2>{{ title }}</h2>
        <SpecLabel v-if="spec" :spec="spec" />
        <slot name="title-extra" />
      </div>
      <p v-if="description" class="page-header-desc">{{ description }}</p>
      <slot name="meta" />
    </div>
    <div v-if="$slots.actions" class="page-header-actions">
      <slot name="actions" />
    </div>
  </div>
</template>

<style scoped>
.page-header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 16px;
  flex-wrap: wrap;
}
.page-header-main {
  min-width: 0;
  flex: 1;
}
.page-header-main :deep(.el-breadcrumb) {
  margin-bottom: 8px;
}
.page-header-title {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}
.page-header-title h2 {
  margin: 0;
  font-size: 20px;
  line-height: 1.4;
}
.page-header-desc {
  margin: 6px 0 0;
  max-width: 900px;
  font-size: 13px;
  line-height: 1.6;
  color: var(--text-sub);
}
.page-header-actions {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 8px;
  flex-wrap: wrap;
  margin-left: auto;
}
@media (max-width: 768px) {
  .page-header-actions {
    width: 100%;
    justify-content: flex-start;
    margin-left: 0;
  }
}
</style>
