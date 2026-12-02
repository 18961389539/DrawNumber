<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import http from '../../api/http'
import { useAuthStore } from '../../stores/auth'

const auth = useAuthStore()
const router = useRouter()
const route = useRoute()

const tab = ref('login')
const loginForm = ref({ account: 'student1', password: 'Student123!' })
const regForm = ref({ username: '', email: '', displayName: '', password: '', departmentId: 1 })
const demoAccounts = ref<any[]>([])
const loading = ref(false)

onMounted(async () => {
  const { data } = await http.get('/auth/demo-accounts')
  demoAccounts.value = data
})

async function handleLogin() {
  loading.value = true
  try {
    const user = await auth.login(loginForm.value.account, loginForm.value.password)
    ElMessage.success(`欢迎回来，${user.displayName}`)
    const redirect = (route.query.redirect as string) || (user.role === 'admin' ? '/admin' : user.role === 'teacher' ? '/teacher' : '/student')
    router.push(redirect)
  } finally {
    loading.value = false
  }
}

async function quickLogin(acc: any) {
  loginForm.value.account = acc.account
  loginForm.value.password = acc.password
  await handleLogin()
}

async function handleRegister() {
  loading.value = true
  try {
    const { data } = await http.post('/auth/register', regForm.value)
    auth.setSession(data.token, data.user)
    ElMessage.success('学生账号注册成功并已自动登录')
    router.push('/student')
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="page-container" style="max-width: 980px">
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
            <el-form label-position="top">
              <el-form-item label="用户名 / 邮箱地址">
                <el-input v-model="loginForm.account" placeholder="请输入账号或邮箱" />
              </el-form-item>
              <el-form-item label="密码">
                <el-input v-model="loginForm.password" type="password" show-password placeholder="请输入密码" @keyup.enter="handleLogin" />
              </el-form-item>
              <el-button type="primary" style="width: 100%" :loading="loading" @click="handleLogin">登录平台</el-button>
            </el-form>

            <el-divider>演示账号一键进入（三端体验）</el-divider>
            <div style="display: flex; flex-direction: column; gap: 8px">
              <el-button v-for="acc in demoAccounts" :key="acc.account" plain @click="quickLogin(acc)">
                {{ acc.label }}（{{ acc.account }} / {{ acc.password }}）
              </el-button>
            </div>
          </el-tab-pane>

          <el-tab-pane label="学生账号注册" name="register">
            <el-form label-position="top">
              <el-form-item label="学号 / 用户名">
                <el-input v-model="regForm.username" placeholder="例如 stu202601" />
              </el-form-item>
              <el-form-item label="邮箱地址">
                <el-input v-model="regForm.email" placeholder="例如 stu202601@school.edu.cn" />
              </el-form-item>
              <el-form-item label="学生名">
                <el-input v-model="regForm.displayName" placeholder="请输入真实姓名" />
              </el-form-item>
              <el-form-item label="所属部门 / 院系">
                <el-select v-model="regForm.departmentId" style="width: 100%">
                  <el-option label="数字媒体学院" :value="1" />
                  <el-option label="游戏美术教研室" :value="2" />
                  <el-option label="影视动画实训班" :value="3" />
                </el-select>
              </el-form-item>
              <el-form-item label="登录密码">
                <el-input v-model="regForm.password" type="password" show-password placeholder="请设置密码" />
              </el-form-item>
              <el-button type="success" style="width: 100%" :loading="loading" @click="handleRegister">完成注册并登录</el-button>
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
@media (max-width: 768px) {
  .auth-grid {
    grid-template-columns: 1fr;
    padding: 16px;
  }
}
</style>
