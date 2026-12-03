<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import type { FormInstance, FormRules } from 'element-plus'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'
import { useUiStore } from '../../stores/ui'

const auth = useAuthStore()
const ui = useUiStore()
const router = useRouter()
const route = useRoute()

const tab = ref('login')
const loginFormRef = ref<FormInstance>()
const regFormRef = ref<FormInstance>()
const loginForm = reactive({ account: '', password: '' })
const regForm = reactive({
  username: '',
  email: '',
  displayName: '',
  password: '',
  confirmPassword: '',
  departmentId: undefined as number | undefined,
})
const departments = ref<{ id: number; name: string }[]>([])
const departmentsError = ref('')
const demoAccounts = ref<any[]>([])
const loading = ref(false)
const loginError = ref('')
const canShowDemo = ref(false)

const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

const loginRules: FormRules = {
  account: [{ required: true, message: '请输入用户名或邮箱', trigger: 'blur' }],
  password: [{ required: true, message: '请输入密码', trigger: 'blur' }],
}

const regRules: FormRules = {
  username: [{ required: true, message: '请输入学号 / 用户名', trigger: 'blur' }],
  email: [
    { required: true, message: '请输入邮箱地址', trigger: 'blur' },
    { validator: (_r, v, cb) => (emailPattern.test(String(v || '').trim()) ? cb() : cb(new Error('请输入有效的邮箱地址'))), trigger: 'blur' },
  ],
  displayName: [{ required: true, message: '请输入真实姓名', trigger: 'blur' }],
  departmentId: [{ required: true, message: '请选择所属部门 / 院系', trigger: 'change' }],
  password: [
    { required: true, message: '请设置登录密码', trigger: 'blur' },
    { min: 6, message: '密码至少 6 位', trigger: 'blur' },
  ],
  confirmPassword: [
    { required: true, message: '请再次输入密码', trigger: 'blur' },
    {
      validator: (_r, v, cb) => (v === regForm.password ? cb() : cb(new Error('两次输入的密码不一致'))),
      trigger: 'blur',
    },
  ],
}

onMounted(async () => {
  canShowDemo.value = import.meta.env.DEV || ui.specBadgeMode
  try {
    const { data } = await http.get('/auth/departments')
    departments.value = data
    departmentsError.value = ''
    if (departments.value.length && regForm.departmentId == null) {
      regForm.departmentId = departments.value[0].id
    }
  } catch {
    departments.value = []
    departmentsError.value = '院系列表暂时无法加载，请刷新页面后重试'
  }
  if (canShowDemo.value) {
    try {
      const { data } = await http.get('/auth/demo-accounts')
      demoAccounts.value = data
    } catch {
      demoAccounts.value = []
    }
  }
})

function afterLogin(user: { displayName: string; role: string }) {
  ElMessage.success(`欢迎回来，${user.displayName}`)
  const redirect = (route.query.redirect as string) || (user.role === 'admin' ? '/admin' : user.role === 'teacher' ? '/teacher' : '/student')
  router.push(redirect)
}

async function handleLogin() {
  loginError.value = ''
  const valid = await loginFormRef.value?.validate().catch(() => false)
  if (!valid) return
  loading.value = true
  try {
    const user = await auth.login(loginForm.account, loginForm.password)
    afterLogin(user)
  } catch (err: any) {
    loginError.value = err?.response?.data?.message || '账号或密码错误'
  } finally {
    loading.value = false
  }
}

async function quickLogin(acc: any) {
  loginForm.account = acc.account
  loginForm.password = acc.password
  loginError.value = ''
  loading.value = true
  try {
    const user = await auth.login(acc.account, acc.password)
    afterLogin(user)
  } catch (err: any) {
    loginError.value = err?.response?.data?.message || '演示账号登录失败'
  } finally {
    loading.value = false
  }
}

async function handleRegister() {
  const valid = await regFormRef.value?.validate().catch(() => false)
  if (!valid) return
  loading.value = true
  try {
    const { data } = await http.post('/auth/register', {
      username: regForm.username,
      email: regForm.email,
      displayName: regForm.displayName,
      password: regForm.password,
      departmentId: regForm.departmentId,
    })
    auth.setSession(data.token, data.user)
    ElMessage.success('学生账号注册成功并已自动登录')
    router.push('/student')
  } catch {
    // 错误提示已由全局请求拦截器展示，避免重复弹窗
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="page-container auth-page" style="max-width: 980px">
    <div class="section-card auth-grid">
      <div class="auth-showcase">
        <el-tag type="warning" effect="dark" size="small">数字媒体与人工智能实训平台</el-tag>
        <h2>数字绘画在线课程及实训平台</h2>
        <p>覆盖 AIGC 创作、StableDiffusion、ZBrush 3D 雕刻、角色/场景原画与 PBR 次世代角色全流程实训。</p>
        <div class="showcase-list">
          <div class="sc-item"><span>9 门</span> 1080P 体系化实训课程</div>
          <div class="sc-item"><span>36 套</span> 配套数字绘画工程源文件</div>
          <div class="sc-item"><span>8,192 级</span> XP-Pen Deco Pro MW Gen2 适配</div>
          <div class="sc-item"><span>五维评估</span> 学习过程 + 作业作品 + 考试 + 考勤</div>
        </div>
      </div>

      <div class="auth-form-pane">
        <el-tabs v-model="tab" stretch>
          <el-tab-pane label="账号登录" name="login">
            <el-form ref="loginFormRef" :model="loginForm" :rules="loginRules" label-position="top" @submit.prevent="handleLogin">
              <el-form-item label="用户名 / 邮箱地址" prop="account">
                <el-input v-model="loginForm.account" placeholder="请输入账号或邮箱" autocomplete="username" />
              </el-form-item>
              <el-form-item label="密码" prop="password">
                <el-input v-model="loginForm.password" type="password" show-password placeholder="请输入密码" autocomplete="current-password" />
              </el-form-item>
              <p v-if="loginError" class="field-error">{{ loginError }}</p>
              <el-button type="primary" style="width: 100%" :loading="loading" native-type="submit">登录平台</el-button>
            </el-form>

            <el-collapse v-if="canShowDemo && demoAccounts.length" class="demo-collapse">
              <el-collapse-item title="演示账号（仅开发 / 验收对照使用）" name="demo">
                <div style="display: flex; flex-direction: column; gap: 8px">
                  <el-button v-for="acc in demoAccounts" :key="acc.account" plain :disabled="loading" @click="quickLogin(acc)">
                    {{ acc.label }}
                  </el-button>
                </div>
              </el-collapse-item>
            </el-collapse>
          </el-tab-pane>

          <el-tab-pane label="学生账号注册" name="register">
            <el-form ref="regFormRef" :model="regForm" :rules="regRules" label-position="top">
              <el-form-item label="学号 / 用户名" prop="username">
                <el-input v-model="regForm.username" placeholder="例如 stu202601" autocomplete="username" />
              </el-form-item>
              <el-form-item label="邮箱地址" prop="email">
                <el-input v-model="regForm.email" placeholder="例如 stu202601@school.edu.cn" autocomplete="email" />
              </el-form-item>
              <el-form-item label="学生名" prop="displayName">
                <el-input v-model="regForm.displayName" placeholder="请输入真实姓名" />
              </el-form-item>
              <el-alert
                v-if="departmentsError"
                :title="departmentsError"
                type="error"
                show-icon
                :closable="false"
                style="margin-bottom: 12px"
              />
              <el-form-item label="所属部门 / 院系" prop="departmentId">
                <el-select v-model="regForm.departmentId" style="width: 100%" placeholder="请选择院系" :disabled="!departments.length">
                  <el-option v-for="d in departments" :key="d.id" :label="d.name" :value="d.id" />
                </el-select>
              </el-form-item>
              <el-form-item label="登录密码" prop="password">
                <el-input v-model="regForm.password" type="password" show-password placeholder="请设置密码（至少 6 位）" autocomplete="new-password" />
              </el-form-item>
              <el-form-item label="确认密码" prop="confirmPassword">
                <el-input v-model="regForm.confirmPassword" type="password" show-password placeholder="请再次输入密码" autocomplete="new-password" />
              </el-form-item>
              <el-button type="success" style="width: 100%" :loading="loading" :disabled="!!departmentsError" @click="handleRegister">完成注册并登录</el-button>
            </el-form>
          </el-tab-pane>
        </el-tabs>
      </div>
    </div>
  </div>
</template>

<style scoped>
.auth-grid {
  display: grid;
  grid-template-columns: 1fr 1.1fr;
  gap: 24px;
  padding: 24px;
  align-items: stretch;
}
.auth-showcase {
  background: linear-gradient(145deg, #0f172a 0%, #1e3a8a 60%, #4338ca 100%);
  color: #fff;
  border-radius: 12px;
  padding: 24px;
  display: flex;
  flex-direction: column;
  justify-content: center;
}
.auth-showcase h2 {
  margin: 12px 0 8px;
  font-size: 22px;
}
.auth-showcase p {
  font-size: 13px;
  line-height: 1.65;
  color: #cbd5e1;
  margin-bottom: 18px;
}
.showcase-list {
  display: flex;
  flex-direction: column;
  gap: 10px;
}
.sc-item {
  background: rgba(255, 255, 255, 0.1);
  border: 1px solid rgba(255, 255, 255, 0.16);
  border-radius: 8px;
  padding: 8px 12px;
  font-size: 13px;
}
.sc-item span {
  font-weight: 700;
  color: #38bdf8;
  margin-right: 6px;
}
.field-error {
  color: var(--el-color-danger);
  font-size: 13px;
  margin: 0 0 10px;
}
.demo-collapse {
  margin-top: 16px;
  border: none;
}
@media (min-width: 769px) {
  .auth-page {
    min-height: calc(100vh - 120px);
    display: flex;
    align-items: center;
  }
  .auth-page .auth-grid {
    width: 100%;
  }
}
@media (max-width: 768px) {
  .auth-grid {
    grid-template-columns: 1fr;
    padding: 16px;
  }
  /* 手机端优先展示登录表单，避免宣传区把表单挤出首屏 */
  .auth-showcase {
    display: none;
  }
}
</style>
