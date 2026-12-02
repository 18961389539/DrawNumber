import { defineStore } from 'pinia'

export const useUiStore = defineStore('ui', {
  state: () => ({
    darkStudio: localStorage.getItem('dp_dark_studio') === '1',
    specBadgeMode: localStorage.getItem('dp_spec_badge') !== '0',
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
    label(specText: string, cleanText?: string): string {
      if (this.specBadgeMode) return specText
      return cleanText ?? specText.replace(/\[([^\]]+)\]/g, '$1')
    },
  },
})
