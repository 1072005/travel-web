<script setup lang="ts">
import { computed, ref } from 'vue'
import { Crown, Check, Plus, ChevronDown, ChevronUp, MapPin, Ellipsis } from '@lucide/vue'
import type { Slot, Command, Proposal } from '../api/planning'
import { photo } from '../api/days'
import { useAuth } from '@/features/auth/stores/authStore'
import PortraitBadge from './PortraitBadge.vue'
import type { Member } from '../api/companions'
const props = defineProps<{
  routeId?: string
  source?: string
  slot: Slot
  people: Member[]
  busy: boolean
  date: string
}>()
const emit = defineEmits<{ change: [cmd: Command]; preview: [id: string]; add: []; close: [] }>()
const auth = useAuth(),
  fold = ref(false),
  menu = ref(''),
  editing = ref(false)
const total = computed(() => props.slot.options.reduce((a, o) => a + o.votes, 0))
const chosen = computed(() => props.slot.options.find((o) => o.id === props.slot.myVote))
const starts = ref(''),
  ends = ref('')
function act(action: string, o?: Proposal) {
  const s = props.slot
  const cmd: Command = { action, slotId: s.id, candidateId: o?.id, version: s.revision }
  if (action === 'vote') {
    cmd.version = s.voteVersion
    if (s.myVote === o?.id) cmd.candidateId = null
  }
  if (action === 'edit' || action === 'withdraw') {
    cmd.version = o!.version
    if (action === 'edit') {
      const note = prompt('交通與備註', o!.note)
      if (note === null) return
      cmd.note = note
    } else if (!confirm('撤回此提案並清除自己對它的投票與安排？')) return
  }
  if (action === 'finalize' && !confirm('確定選擇「' + o!.place.data.name + '」並停止投票？'))
    return
  if (action === 'time') {
    if (
      total.value &&
      !confirm('改時間後，原本的 ' + total.value + ' 票需要旅伴重新確認才會計票。確定繼續？')
    )
      return
    Object.assign(cmd, { start: starts.value + ':00', end: ends.value + ':00', confirm: true })
    editing.value = false
  }
  menu.value = ''
  emit('change', cmd)
}
function choose(e: Event) {
  const el = e.target as HTMLSelectElement,
    v = el.value,
    s = props.slot
  el.value = s.skip ? 'skip' : s.myChoice || ''
  emit('change', {
    action: 'choice',
    slotId: s.id,
    candidateId: v === 'skip' ? null : v || null,
    skip: v === 'skip',
    version: s.choiceVersion,
  })
}
</script>
<template>
  <article class="group-card">
    <button
      class="summary"
      @click="slot.options.length === 1 && !slot.finalId ? emit('close') : (fold = !fold)"
      :aria-expanded="!fold"
    >
      <div>
        <strong>{{ slot.start.slice(0, 5) }} – {{ slot.end.slice(0, 5) }}</strong>
        <h3>{{ slot.finalId ? '已定案' : slot.options.length + ' 個提案' }}</h3>
      </div>
      <span>{{ total ? total + ' 人已投票' : '尚未投票' }}</span><component
        :is="fold ? ChevronDown : ChevronUp"
      />
    </button>
    <p v-if="slot.pendingVote && !slot.finalId" class="text-amber-800 text-sm">
      時間已變更，請確認原投票或改投。
    </p>
    <p v-if="slot.tied && !slot.finalId" class="text-amber-800 text-sm">
      並列第一 ·
      {{
        slot.options
          .filter((o) => o.votes === slot.options[0].votes)
          .map((o) => o.place.data.name)
          .join('、')
      }}
    </p>
    <p v-if="fold && chosen">我投給了 {{ chosen.place.data.name }}</p>
    <template v-for="o in slot.options" :key="o.id">
      <div
        v-if="!fold || o.id === slot.preview"
        class="option"
        :class="{ selected: o.id === slot.myVote }"
      >
        <button class="locate" @click="emit('preview', o.id)">
          <img v-if="photo(o.place)" :src="photo(o.place)" alt="" /><span v-else class="empty"
            ><MapPin
          /></span>
          <div class="min-w-0">
            <b class="block truncate"
              ><Crown
                v-if="o.id === slot.preview && (slot.finalId || (total && !slot.tied))"
                class="inline text-yellow-500 fill-yellow-400"
              />
              {{ o.place.data.name }}</b
            >
            <span v-if="routeId === o.id && source" class="source">{{ source }}</span><small
              v-if="o.author"
              ><PortraitBadge
                v-if="people.find((m) => m.alias === o.authorAlias)"
                :member="people.find((m) => m.alias === o.authorAlias)!"
              />{{ o.author }}{{ o.authorAlias ? ' 提案' : '' }}</small
            >
            <span v-if="o.contributors?.length" class="block text-xs"
              >共同提案 · {{ o.contributors.join('、') }}</span
            ><span class="block truncate text-xs" v-if="o.note">{{ o.note }}</span>
          </div>
        </button>
        <b>{{ o.votes }} 票</b>
        <button
          v-if="auth.user && !slot.finalId"
          class="vote"
          :disabled="busy"
          :aria-pressed="slot.myVote === o.id"
          :title="slot.myVote === o.id ? '收回投票' : o.place.data.name"
          @click="act('vote', o)"
        >
          <Check v-if="slot.myVote === o.id" />{{
            slot.myVote === o.id
              ? '已投票'
              : slot.pendingVote === o.id
                ? '確認'
                : slot.myVote
                  ? '改投'
                  : '投票'
          }}
        </button>
        <span v-else-if="slot.finalId === o.id" class="text-blue-700">已定案</span>
        <button
          class="more"
          :aria-label="o.place.data.name + ' 選項'"
          @click="menu = menu === o.id ? '' : o.id"
        >
          <Ellipsis />
        </button>
        <div v-if="menu === o.id" class="flex flex-wrap col-span-full text-sm">
          <RouterLink class="btn" :to="'/places/' + o.place.id">景點詳情</RouterLink>
          <template v-if="!slot.finalId">
            <template v-if="o.mine || auth.user?.isAdmin"
              ><button @click="act('edit', o)">修改備註</button
              ><button v-if="!o.original" @click="act('withdraw', o)">撤回提案</button></template
            >
            <button v-if="auth.user?.isAdmin" @click="act('finalize', o)">定案</button>
            <button
              v-if="slot.canEdit"
              @click="
                () => {
                  editing = true
                  starts = slot.start.slice(0, 5)
                  ends = slot.end.slice(0, 5)
                }
              "
            >
              調整時間
            </button>
          </template>
        </div>
      </div>
    </template>
    <form v-if="editing" class="flex items-center flex-wrap" @submit.prevent="act('time')">
      <input type="time" required v-model="starts" />–<input
        type="time"
        required
        v-model="ends"
      /><button>儲存時間</button><button type="button" @click="editing = false">取消</button>
    </form>
    <footer v-if="auth.user && !fold">
      <button v-if="!slot.finalId" @click="emit('add')"><Plus />新增提案</button>
      <button v-else-if="auth.user.isAdmin" @click="act('reopen')">重新開放投票</button>
      <label
        >我的安排
        <select :value="slot.skip ? 'skip' : slot.myChoice || ''" @change="choose" :disabled="busy">
          <option value="">沿用共同安排</option>
          <option v-for="o in slot.options" :key="o.id" :value="o.id">
            {{ o.place.data.name }}
          </option>
          <option value="skip">跳過此站</option>
        </select></label
      >
    </footer>
    <RouterLink
      v-else-if="!auth.user"
      class="btn text-blue-700"
      :to="{ path: '/login', query: { day: date } }"
      >登入提案與投票</RouterLink
    >
  </article>
</template>
<style scoped>
.group-card {
  flex: 1;
  min-width: 0;
  border: 1.5px solid #1658ff;
  border-radius: 16px;
  margin: 6px 0;
  padding: 5px 10px;
  background: white;
  container-type: inline-size;
}
.summary,
footer,
.locate,
small {
  display: flex;
  align-items: center;
  gap: 9px;
  text-align: left;
}
.summary {
  width: 100%;
  justify-content: start;
  padding: 4px 8px;
  line-height: 1.3;
}
.summary span {
  margin-left: auto;
  font-size: 14px;
  color: #475569;
}
.summary svg,
strong,
footer button {
  color: #094ee6;
}
.summary h3,
.locate b,
strong {
  font-size: 18px;
  font-weight: 800;
}
.option {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto auto auto;
  align-items: center;
  gap: 8px;
  border-radius: 11px;
  padding: 5px 0 5px 7px;
}
.selected {
  background: linear-gradient(105deg, #f6f9ff, #e3ecff);
}
.locate {
  padding: 0;
  justify-content: start;
  min-width: 0;
  overflow: hidden;
}
.locate > img,
.empty {
  width: 29%;
  height: 74px;
  object-fit: cover;
  border-radius: 9px;
  flex: none;
}
.empty {
  display: grid;
  place-items: center;
  background: #eef2f7;
}
small {
  color: #46505f;
  font-size: 14px;
  margin-top: 3px;
}
small .portrait {
  height: 24px;
  width: 24px;
  font-size: 11px;
}
.vote {
  border: 1px solid #1658ff;
  color: #104de0;
  padding: 3px;
  width: 96px;
  font-weight: 700;
  gap: 3px;
}
.selected .vote {
  color: white;
  background: #1054f5;
}
.more {
  padding: 0;
  width: 27px;
}
footer {
  justify-content: space-between;
  border-top: 1px solid #e0e5ee;
  margin-top: 4px;
  font-weight: 600;
  flex-wrap: wrap;
}
footer select,
input {
  max-width: 155px;
  border: 1px solid #cbd5e1;
  padding: 4px;
  border-radius: 7px;
}
@container (max-width:440px) {
  .option {
    gap: 4px;
    padding-left: 3px;
    font-size: 14px;
  }
  .locate {
    gap: 6px;
  }
  .locate b,
  strong,
  .summary h3 {
    font-size: 15px;
  }
  .locate > img,
  .empty {
    height: 54px;
    width: 31%;
  }
  .vote {
    width: 62px;
    font-size: 14px;
  }
  .more {
    width: 22px;
  }
  .vote svg,
  small .portrait {
    display: none;
  }
  small,
  footer,
  .summary span {
    font-size: 12px;
  }
  footer select {
    max-width: 98px;
  }
  button,
  footer select {
    min-height: 44px;
  }
  footer button {
    padding: 0;
  }
  .summary {
    padding: 4px;
  }
}
footer label {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  white-space: nowrap;
}
footer label select {
  width: auto;
}
.source {
  font-size: 12px;
  color: #164acf;
  font-weight: 600;
}
@container (min-width:530px) {
  .locate > img,
  .empty {
    width: 155px;
    height: 74px;
  }
  .locate b,
  .summary h3,
  strong {
    font-size: 20px;
  }
  .option > b {
    font-size: 18px;
  }
}
@container (max-width:440px) {
  footer label {
    gap: 3px;
  }
  .option .more {
    min-height: 44px;
  }
  .locate .source {
    font-size: 11px;
  }
}
</style>
