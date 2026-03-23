import { createApp } from 'vue'
import './style.css'
import App from './App.vue'

const el = document.getElementById('crm-app')
if (el) {
  createApp(App).mount(el)
}
