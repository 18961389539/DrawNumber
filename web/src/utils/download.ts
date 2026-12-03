import http from '../api/http'

// 课程资料下载：先换取短时签名地址，再交给浏览器原生下载。
// 这样大工程包由浏览器直接写盘，不会整包进入页面内存，也不受普通接口超时限制。
export async function downloadCourseFile(fileId: number) {
  const { data } = await http.get(`/media/files/${fileId}/ticket`)
  const link = document.createElement('a')
  link.href = data.url
  if (data.fileName) link.download = data.fileName
  document.body.appendChild(link)
  link.click()
  link.remove()
}
