<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'

const auth = useAuthStore()
const form = ref({ displayName: '', bio: '', departmentId: 1 })
const departments = ref<any[]>([])
const saving = ref(false)

onMounted(async () => {
  const { data } = await http.get('/auth/me')
  form.value.displayName = data.displayName
  form.value.bio = data.bio || ''
  form.value.departmentId = data.departmentId
  departments.value = data.departments || []
})

async function saveProfile() {
  saving.value = true
  try {
    await http.put('/auth/profile', form.value)
    await auth.refreshMe()
    ElMessage.success('个人主页和信息维护已保存')
  } finally {
    saving.value = false
  }
}

async function onAvatarChange(ev: Event) {
  const input = ev.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  const fd = new FormData()
  fd.append('file', file)
  const { data } = await http.post('/auth/avatar', fd)
  await auth.refreshMe()
  ElMessage.success(`头像已更新：${data.avatarUrl}`)
}
</script>

<template>
  <div class="page-container" style="max-width: 780px">
    <div style="margin-bottom: 12px">
      <el-breadcrumb separator="/">
        <el-breadcrumb-item :to="{ path: '/' }">首页</el-breadcrumb-item>
        <el-breadcrumb-item>个人主页与信息维护</el-breadcrumb-item>
      </el-breadcrumb>
    </div>

    <div class="section-card">
      <div class="flex-between" style="margin-bottom: 16px">
        <h2 style="margin: 0">个人主页和信息维护</h2>
        <el-tag>{{ auth.user?.studentPermission }}</el-tag>
      </div>

      <div style="display: flex; align-items: center; gap: 18px; margin-bottom: 20px; flex-wrap: wrap">
        <el-avatar :size="72" :src="auth.user?.avatarUrl || undefined">
          {{ auth.user?.displayName?.slice(0, 1) }}
        </el-avatar>
        <div>
          <div style="font-weight: 700; font-size: 18px">{{ auth.user?.displayName }}（{{ auth.user?.username }}）</div>
          <div style="color: var(--text-sub); font-size: 13px; margin: 4px 0">邮箱：{{ auth.user?.email }}</div>
          <label class="el-button el-button--small el-button--primary is-plain" style="cursor: pointer">
            上传新头像（支持 JPG / GIF / PNG）
            <input type="file" accept=".jpg,.jpeg,.gif,.png" style="display: none" @change="onAvatarChange" />
          </label>
        </div>
      </div>

      <el-form label-width="110px">
        <el-form-item label="姓名 / 昵称">
          <el-input v-model="form.displayName" />
        </el-form-item>
        <el-form-item label="所属部门/院系">
          <el-select v-model="form.departmentId" style="width: 100%">
            <el-option v-for="d in departments" :key="d.id" :label="d.name" :value="d.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="个人简介">
          <el-input v-model="form.bio" type="textarea" :rows="3" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="saving" @click="saveProfile">保存信息维护</el-button>
        </el-form-item>
      </el-form>
    </div>
  </div>
</template>
