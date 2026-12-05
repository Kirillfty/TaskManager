
<script setup lang="ts">
import { ref } from 'vue'
import {btn} from './functions'
import { api } from '../api'
const props = defineProps({
  show: Boolean,
  id: Number,
  userId:Number
})

const updateTask = ref({
  title: '',
  description: '',
  status: '',
})
async function Edit() {
  await api.put('/api/Task/',{
    id: props.id,
    title: updateTask.value.title,
    description: updateTask.value.description,
    status: updateTask.value.status
  })
}
defineEmits(['close'])
</script>

<template>
  <div v-if="show" class="modal">
    <div class="content">
      <input type="text" placeholder="Title" v-model="updateTask.title" />
      <input type="text" placeholder="Description" v-model="updateTask.description" />
      <select v-model="updateTask.status">
        <option value="Done">Done</option>
        <option value="Complete">Completed</option>
      </select>
      <button @click="$emit('close'),btn()" class="delete-btn">Закрыть</button>
      <button @click="Edit(),btn()" class="edit-btn">Изменить</button>
    </div>
  </div>
</template>

<style scoped>
.modal {
  position: fixed;
  inset: 0;
  background: #0008;
  display: grid;
  place-items: center;
}

.content {
  background: white;
  color: black;
  padding: 20px;
  border-radius: 10px;
}
input {
  display: block;
  margin-bottom: 10px;
  width: 100%;
  padding: 5px;
}
</style>
