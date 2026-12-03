export function questionTypeLabel(type: string | undefined | null): string {
  const map: Record<string, string> = {
    single: '单选题',
    multiple: '多选题',
    judge: '判断题',
    fill: '填空题',
    essay: '主观/实操题',
  }
  return (type && map[type]) || type || '题目'
}

export function activityTypeLabel(type: string | undefined | null): string {
  const map: Record<string, string> = {
    join_course: '加入课程',
    start_study: '开始学习',
    favorite_course: '收藏课程',
    complete_task: '完成任务',
  }
  return (type && map[type]) || type || '动态'
}

export function submissionTypeLabel(type: string | undefined | null): string {
  if (type === 'game_art') return '游戏美术'
  if (type === 'film_animation') return '影视动画'
  if (type === 'homework') return '实训作业'
  return type ? '实训作业' : '实训作业'
}

export function taskTypeLabel(type: string | undefined | null): string {
  const map: Record<string, string> = {
    video: '视频',
    live: '直播',
    article: '图文',
    audio: '音频',
    practice: '实训',
    homework: '作业',
  }
  return (type && map[type]) || type || '学习任务'
}

export function examStatusLabel(status: string | undefined | null): string {
  if (status === 'graded') return '已批阅'
  if (status === 'ungraded') return '未批阅'
  return '未交卷'
}

export function examStatusType(status: string | undefined | null): 'success' | 'warning' | 'danger' {
  if (status === 'graded') return 'success'
  if (status === 'ungraded') return 'warning'
  return 'danger'
}

export function projectStatusLabel(status: string | undefined | null): string {
  const map: Record<string, string> = {
    completed: '已完成',
    in_progress: '实训中',
    ongoing: '实训中',
    not_started: '未开始',
    unstarted: '未开始',
    pending: '待开始',
  }
  if (!status) return '—'
  return map[status] || map[status.toLowerCase()] || status
}

export function permissionLabel(perm: string | undefined | null): string {
  const map: Record<string, string> = {
    standard: '标准实训权限',
    limited: '受限权限',
    full: '完整权限',
    restricted: '受限权限',
  }
  if (!perm) return '普通权限'
  return map[perm] || map[perm.toLowerCase()] || perm
}

export function noteContent(note: { content?: string; Content?: string } | string | null | undefined): string {
  if (note == null) return ''
  if (typeof note === 'string') return note
  return note.content || note.Content || ''
}
