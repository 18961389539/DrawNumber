import { defineStore } from 'pinia'

export const useUiStore = defineStore('ui', {
  state: () => ({
    darkStudio: localStorage.getItem('dp_dark_studio') === '1',
    // 验收对照默认关闭，避免日常教学界面出现标书方括号文案
    specBadgeMode: localStorage.getItem('dp_spec_badge') === '1',
    examFocus: false,
  }),
  actions: {
    applyTheme() {
      const root = document.documentElement
      if (this.darkStudio) {
        root.classList.add('dark', 'studio-dark')
      } else {
        root.classList.remove('dark', 'studio-dark')
      }
    },
    toggleDarkStudio() {
      this.darkStudio = !this.darkStudio
      localStorage.setItem('dp_dark_studio', this.darkStudio ? '1' : '0')
      this.applyTheme()
    },
    toggleSpecBadgeMode() {
      this.specBadgeMode = !this.specBadgeMode
      localStorage.setItem('dp_spec_badge', this.specBadgeMode ? '1' : '0')
    },
    setSpecBadgeMode(on: boolean) {
      this.specBadgeMode = on
      localStorage.setItem('dp_spec_badge', on ? '1' : '0')
    },
    setExamFocus(on: boolean) {
      this.examFocus = on
    },
  },
})
