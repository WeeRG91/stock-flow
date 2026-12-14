import { createApp } from 'vue'
import { VueQueryPlugin } from '@tanstack/vue-query'
import './style.css'
import App from './App.vue'
import { router } from './app/router'
import { queryClient } from './app/queryClient'

createApp(App)
  .use(VueQueryPlugin, { queryClient })
  .use(router)
  .mount('#app')