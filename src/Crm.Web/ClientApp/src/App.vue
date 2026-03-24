<script setup lang="ts">
import { onMounted, ref, reactive, computed, watch } from 'vue'

const api = (path: string) => path.startsWith('/') ? path : `/api/${path}`

async function fetchJson<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(api(path), {
    credentials: 'include',
    headers: { 'Content-Type': 'application/json', ...(init?.headers || {}) },
    ...init,
  })
  if (!res.ok) {
    const t = await res.text()
    throw new Error(t || res.statusText)
  }
  if (res.status === 204) return undefined as T
  return res.json() as Promise<T>
}

interface ProgramDto {
  id: number
  name: string
  code: string
  metadata?: string | null
}

interface IntakeCriterion {
  code: string
  text: string
}

interface CaseRow {
  id: number
  enrollmentNumber: string
  status: string
  intakeReplyStatus: string
  intakeReplyNote: string | null
  patientName: string | null
  chartNumber: string | null
  programName: string
  programCode: string
  followUpFlag: boolean
  followUpDate: string | null
  patientSnapshotJson?: string | null
  createdAt?: string
  caseManagerName?: string | null
  followUpNote?: string | null
  defaultReportingPhysicianName?: string | null
  enrollingPhysicianName?: string | null
  latestEncounterSource?: string | null
  latestEncounterVisitedAt?: string | null
  latestEncounterDischargeAt?: string | null
  latestEncounterPhysicianName?: string | null
  latestEncounterDiagnosisText?: string | null
  latestEncounterIcdCode?: string | null
  enrolledAt?: string | null
  closedAt?: string | null
  closedReasonCode?: string | null
}

interface Paged<T> {
  items: T[]
  totalCount: number
  page: number
  pageSize: number
}

/** 個管彈窗「不收案」：與 rejectReasonsJson 對應之代碼 */
type RejectReasonCode =
  | 'NOT_ELIGIBLE'
  | 'TRANSFER_DEPT'
  | 'DEATH'
  | 'TRANSFER_HOSPITAL'
  | 'OTHER'

const rejectReasonOptions: { code: RejectReasonCode; label: string }[] = [
  { code: 'NOT_ELIGIBLE', label: '不符條件' },
  { code: 'TRANSFER_DEPT', label: '轉科' },
  { code: 'DEATH', label: '死亡' },
  { code: 'TRANSFER_HOSPITAL', label: '轉他院' },
  { code: 'OTHER', label: '其他' },
]

function defaultRejectReasonFlags(): Record<RejectReasonCode, boolean> {
  return {
    NOT_ELIGIBLE: false,
    TRANSFER_DEPT: false,
    DEATH: false,
    TRANSFER_HOSPITAL: false,
    OTHER: false,
  }
}

/** 解析 API 之 rejectReasonsJson（新格式物件或舊格式陣列） */
function parseRejectReasonsFromJson(json: string | null): {
  flags: Record<RejectReasonCode, boolean>
  note: string
} {
  const flags = defaultRejectReasonFlags()
  let note = ''
  if (!json?.trim()) return { flags, note }
  try {
    const o = JSON.parse(json) as unknown
    if (Array.isArray(o)) {
      for (const item of o) {
        const row = item as { code?: string; label?: string }
        const c = row?.code
        if (c === 'NOT_CRITERIA' || c === 'NOT_ELIGIBLE') flags.NOT_ELIGIBLE = true
        else if (c && c in flags) flags[c as RejectReasonCode] = true
        if (row?.label?.trim()) note = note ? `${note}；${row.label}` : row.label
      }
      return { flags, note }
    }
    if (o && typeof o === 'object' && !Array.isArray(o)) {
      const obj = o as { reasons?: unknown; note?: unknown }
      if (Array.isArray(obj.reasons)) {
        for (const c of obj.reasons) {
          if (typeof c === 'string' && c === 'NOT_CRITERIA') flags.NOT_ELIGIBLE = true
          else if (typeof c === 'string' && c in flags) flags[c as RejectReasonCode] = true
        }
      }
      if (typeof obj.note === 'string') note = obj.note
      return { flags, note }
    }
  } catch {
    /* ignore */
  }
  return { flags, note }
}

function serializeRejectReasonsPayload(
  flags: Record<RejectReasonCode, boolean>,
  note: string,
): string | null {
  const reasons = rejectReasonOptions.filter((x) => flags[x.code]).map((x) => x.code)
  const n = note.trim()
  if (!reasons.length && !n) return null
  return JSON.stringify({ reasons, note: n })
}

interface CaseDetail {
  id: number
  diseaseProgramId: number
  programName: string
  programCode: string
  enrollmentNumber: string
  status: string
  intakeReplyStatus: string
  intakeReplyNote: string | null
  enrolledAt: string | null
  closedAt: string | null
  closedReasonCode: string | null
  rejectReasonsJson: string | null
  patientName: string | null
  chartNumber: string | null
  idNumber: string | null
  phone1: string | null
  phone2: string | null
  address: string | null
  caseManagerName: string | null
  enrollingPhysicianName: string | null
  defaultReportingPhysicianName: string | null
  indicatorStatistics: boolean
  followUpFlag: boolean
  followUpDate: string | null
  followUpNote: string | null
  otherNote: string | null
  patientSnapshotJson: string | null
}

interface VisitDto {
  id: number
  visitDate: string
  visitMode: string
  phase: string
  scheduleNextFollowUp: boolean
  nextFollowUpAt: string | null
  intervieweesJson: string | null
  primaryCaregiver: string | null
  assessmentPayloadJson: string | null
  createdAt: string
}

interface EncounterDto {
  id: number
  source: string
  visitedAt: string
  department: string | null
  dischargeAt: string | null
  physicianName: string | null
  diagnosisText: string | null
  icdCode: string | null
}

const caseStaff =
  typeof window !== 'undefined' && window.__crmConfig?.caseStaff === true

const programs = ref<ProgramDto[]>([])
const cases = ref<CaseRow[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = 20
const programId = ref<number | ''>('')
/** 門診／追蹤以外：CaseStatus 篩選 */
const status = ref<string>('')
/** 追蹤紀錄：回覆狀態（IntakeReplyStatus） */
const replyStatus = ref<string>('')
/** 追蹤紀錄／個案管理：進階篩選 */
const filterChartNumber = ref('')
const filterPatientName = ref('')
const filterAdmissionFrom = ref('')
const filterAdmissionTo = ref('')
const filterOpdFrom = ref('')
const filterOpdTo = ref('')
/** 追蹤紀錄／個案管理：顯示「專案收案條件」（臨床條件固定顯示） */
const showProgramIntakeConditions = ref(false)
const loading = ref(false)
const err = ref<string | null>(null)
const activeTab = ref<'tracking' | 'case' | 'opd' | 'plan'>('tracking')
const intakeBusyId = ref<number | null>(null)
const statusModalOpen = ref(false)
const statusModalLoading = ref(false)
const statusForm = ref<{
  id: number
  enrollmentNumber: string
  patientName: string | null
  chartNumber: string | null
  intakeReplyStatus: string
  intakeReplyNote: string
  enrolledAtLocal: string
} | null>(null)

const modalOpen = ref(false)
const modalCase = ref<CaseDetail | null>(null)
/** 個管彈窗：案件狀態為「不收案」時之原因勾選與備註（序列化至 rejectReasonsJson） */
const modalRejectReasonFlags = reactive(defaultRejectReasonFlags())
const modalRejectReasonNote = ref('')
const modalVisits = ref<VisitDto[]>([])
const modalEncounters = ref<EncounterDto[]>([])
const modalTab = ref<'basic' | 'course' | 'visit'>('basic')
const saving = ref(false)
const visitFormSaving = ref(false)
/** 訪視表單：null 為新增，有值為修改該筆 Id */
const visitEditingId = ref<number | null>(null)

type VisitModeStr = 'InPerson' | 'Phone' | 'Other'
type VisitPhaseStr = 'PreDischarge' | 'PostDischarge30d' | 'PostDischarge90d' | 'Other'

const visitForm = ref({
  visitDate: '',
  visitMode: 'InPerson' as VisitModeStr,
  phase: 'PreDischarge' as VisitPhaseStr,
  scheduleNextFollowUp: false,
  nextFollowUpAt: '',
  intervieweesJson: '',
  primaryCaregiver: '',
  assessmentPayloadJson: '',
})

const createModalOpen = ref(false)
const createSaving = ref(false)
/** 自「個案管理」手動新增成功後，切換至追蹤紀錄時顯示之提示 */
const createRedirectNotice = ref('')
const createForm = ref({
  diseaseProgramId: '' as number | '',
  patientName: '',
  chartNumber: '',
  phone1: '',
})

const statusLabel: Record<string, string> = {
  PendingIntake: '待收案',
  Enrolled: '收案',
  Closed: '結案',
  Rejected: '不收案',
}

/** 追蹤清單：病人來源縮寫 */
function formatEncounterSourceShort(source: string | null | undefined): string {
  if (!source) return '—'
  if (source === '門診') return '門'
  if (source === '急診') return '急'
  if (source === '住院') return '住'
  return source
}

function formatDateOnly(iso: string | null | undefined): string {
  if (!iso) return '—'
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return '—'
  return d.toLocaleDateString('zh-TW', { year: 'numeric', month: '2-digit', day: '2-digit' })
}

/** 就診日或住院起迄（住院有出院日時顯示區間） */
function formatEncounterPeriod(c: CaseRow): string {
  if (!c.latestEncounterVisitedAt) return '—'
  const v = formatDateOnly(c.latestEncounterVisitedAt)
  if (c.latestEncounterSource === '住院' && c.latestEncounterDischargeAt) {
    return `${v}－${formatDateOnly(c.latestEncounterDischargeAt)}`
  }
  return v
}

function formatDateTimeZh(iso: string | null | undefined): string {
  if (!iso) return '—'
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return '—'
  return d.toLocaleString('zh-TW', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  })
}

/** 由 EMR 快照 JSON 解析性別／年齡（欄位名可擴充） */
function formatGenderAge(snapshotJson: string | null | undefined): string {
  if (!snapshotJson?.trim()) return '—'
  try {
    const o = JSON.parse(snapshotJson) as Record<string, unknown>
    const g = o.gender ?? o.sex ?? o.Gender
    const age = o.age ?? o.年齡 ?? o.Age
    const parts: string[] = []
    if (typeof g === 'string' && g.trim()) {
      const t = g.trim().toUpperCase()
      parts.push(t === 'M' ? '男' : t === 'F' ? '女' : g)
    }
    if (typeof age === 'number' && Number.isFinite(age)) parts.push(`${age}歲`)
    else if (typeof age === 'string' && age.trim()) parts.push(age.trim())
    return parts.length ? parts.join('／') : '—'
  } catch {
    return '—'
  }
}

/** 病人快照 JSON：診斷日（欄位名可擴充） */
function formatDiagnosisDateFromSnapshot(snapshotJson: string | null | undefined): string {
  if (!snapshotJson?.trim()) return '—'
  try {
    const o = JSON.parse(snapshotJson) as Record<string, unknown>
    const d = o.diagnosisDate ?? o.診斷日 ?? o.diagnosis_date ?? o.DiagnosisDate
    if (typeof d === 'string' && d.trim()) return formatDateOnly(d)
    return '—'
  } catch {
    return '—'
  }
}

function formatAttendingPhysician(c: CaseRow): string {
  const a =
    c.latestEncounterPhysicianName?.trim() ||
    c.defaultReportingPhysicianName?.trim() ||
    c.enrollingPhysicianName?.trim()
  return a || '—'
}

/** 觸發條件：優先顯示最新就醫診斷／ICD */
function formatTriggerCondition(c: CaseRow): string {
  const icd = c.latestEncounterIcdCode?.trim()
  const dx = c.latestEncounterDiagnosisText?.trim()
  if (icd && dx) return `${icd} ${dx}`
  if (dx) return dx
  if (icd) return icd
  return '—'
}

/** 個案清單：結案時間＋原因代碼（若有） */
function formatCloseInfo(c: CaseRow): string {
  if (!c.closedAt) return '—'
  const date = formatDateTimeZh(c.closedAt)
  const reason = c.closedReasonCode?.trim()
  if (reason) return `${date}（${reason}）`
  return date
}

/** 個案清單：追蹤註記（旗標／日期／備註） */
function formatTrackingNoteColumn(c: CaseRow): string {
  const parts: string[] = []
  if (c.followUpFlag) parts.push('追蹤')
  if (c.followUpDate) parts.push(`預定 ${formatDateOnly(c.followUpDate)}`)
  const note = c.followUpNote?.trim()
  if (note) parts.push(note)
  return parts.length ? parts.join('；') : '—'
}

/**
 * 疾病計畫 Code → 徽章背景色（與種子 DiseaseProgram.Code 對應）。
 * 務必使用 `bg-*` + `text-dark`（必要時）；勿用 `text-bg-*`（Bootstrap 5.2+ 才有，專案為 lib/bootstrap 5.1 無此類別）。
 */
function programBadgeClass(programCode: string): string {
  const map: Record<string, string> = {
    PAIN_CARE: 'bg-primary',
    JOINT_REPLACEMENT: 'bg-success',
    TBI: 'bg-info text-dark',
    DEMENTIA: 'bg-warning text-dark',
  }
  return map[programCode] ?? 'bg-secondary'
}

/** 由 Index.cshtml 的 __crmConfig.externalUrls 設定；可用佔位：{chartNumber}、{enrollmentNumber}、{id} */
function expandExternalUrlTemplate(tpl: string, c: CaseRow): string | null {
  const t = tpl.trim()
  if (!t) return null
  const href = t
    .replaceAll('{chartNumber}', encodeURIComponent(c.chartNumber ?? ''))
    .replaceAll('{enrollmentNumber}', encodeURIComponent(c.enrollmentNumber ?? ''))
    .replaceAll('{id}', String(c.id))
  return href.length ? href : null
}

/** 每列只呼叫一次：讀取設定並展開三個外部連結，避免 v-if 與 :href 重複計算 */
function externalShortcutHrefs(c: CaseRow): {
  ehr: string | null
  report: string | null
  patientHome: string | null
} {
  if (typeof window === 'undefined') {
    return { ehr: null, report: null, patientHome: null }
  }
  const urls = window.__crmConfig?.externalUrls
  return {
    ehr: expandExternalUrlTemplate(urls?.ehr ?? '', c),
    report: expandExternalUrlTemplate(urls?.report ?? '', c),
    patientHome: expandExternalUrlTemplate(urls?.patientHome ?? '', c),
  }
}

function filterValidCriteria(arr: unknown): IntakeCriterion[] {
  if (!Array.isArray(arr)) return []
  return arr.filter(
    (x): x is IntakeCriterion =>
      x != null &&
      typeof (x as IntakeCriterion).text === 'string' &&
      (x as IntakeCriterion).text.length > 0,
  )
}

/** 臨床符合條件：clinicalCriteria；舊版 intakeCriteria 視為臨床。專案：programCriteria。 */
function parseCriteriaList(
  metadata: string | null | undefined,
  kind: 'clinical' | 'program',
): IntakeCriterion[] {
  if (!metadata?.trim()) return []
  try {
    const o = JSON.parse(metadata) as {
      clinicalCriteria?: IntakeCriterion[]
      programCriteria?: IntakeCriterion[]
      intakeCriteria?: IntakeCriterion[]
    }
    if (kind === 'clinical') {
      if (Array.isArray(o.clinicalCriteria)) return filterValidCriteria(o.clinicalCriteria)
      if (Array.isArray(o.intakeCriteria)) return filterValidCriteria(o.intakeCriteria)
      return []
    }
    if (Array.isArray(o.programCriteria)) return filterValidCriteria(o.programCriteria)
    return []
  } catch {
    return []
  }
}

function criteriaBlocksFor(kind: 'clinical' | 'program') {
  if (programId.value === '') {
    return programs.value.map((p) => ({
      programName: p.name,
      items: parseCriteriaList(p.metadata, kind),
    }))
  }
  const p = programs.value.find((x) => x.id === programId.value)
  return p ? [{ programName: p.name, items: parseCriteriaList(p.metadata, kind) }] : []
}

const showCriteriaReferencePanels = computed(
  () => activeTab.value === 'tracking' || activeTab.value === 'case',
)

const clinicalCriteriaBlocks = computed(() => {
  if (!showCriteriaReferencePanels.value)
    return [] as { programName: string; items: IntakeCriterion[] }[]
  return criteriaBlocksFor('clinical')
})

const programCriteriaBlocks = computed(() => {
  if (!showCriteriaReferencePanels.value || !showProgramIntakeConditions.value)
    return [] as { programName: string; items: IntakeCriterion[] }[]
  return criteriaBlocksFor('program')
})

/** 個管紀錄彈窗：目前案件之疾病計畫收案條件（metadata） */
const modalClinicalCriteriaTexts = computed(() => {
  const id = modalCase.value?.diseaseProgramId
  if (id == null) return [] as string[]
  const p = programs.value.find((x) => x.id === id)
  return p?.metadata ? parseCriteriaList(p.metadata, 'clinical').map((c) => c.text) : []
})

const modalProgramCriteriaTexts = computed(() => {
  const id = modalCase.value?.diseaseProgramId
  if (id == null) return [] as string[]
  const p = programs.value.find((x) => x.id === id)
  return p?.metadata ? parseCriteriaList(p.metadata, 'program').map((c) => c.text) : []
})

async function loadPrograms() {
  programs.value = await fetchJson<ProgramDto[]>('/api/programs')
}

async function loadCases() {
  loading.value = true
  err.value = null
  try {
    const q = new URLSearchParams()
    q.set('page', String(page.value))
    q.set('pageSize', String(pageSize))
    if (programId.value !== '') q.set('diseaseProgramId', String(programId.value))
    if (activeTab.value === 'case') {
      q.set('enrolledOnly', 'true')
      if (status.value) q.set('status', status.value)
    } else if (activeTab.value === 'tracking') {
      if (replyStatus.value) q.set('intakeReplyStatus', replyStatus.value)
    } else if (status.value) q.set('status', status.value)
    if (activeTab.value === 'tracking' || activeTab.value === 'case') {
      const cn = filterChartNumber.value.trim()
      if (cn) q.set('chartNumber', cn)
      const pn = filterPatientName.value.trim()
      if (pn) q.set('patientName', pn)
      if (filterAdmissionFrom.value) q.set('admissionDateFrom', filterAdmissionFrom.value)
      if (filterAdmissionTo.value) q.set('admissionDateTo', filterAdmissionTo.value)
      if (filterOpdFrom.value) q.set('outpatientDateFrom', filterOpdFrom.value)
      if (filterOpdTo.value) q.set('outpatientDateTo', filterOpdTo.value)
    }
    const data = await fetchJson<Paged<CaseRow>>('/api/cases?' + q.toString())
    cases.value = data.items
    totalCount.value = data.totalCount
  } catch (e: unknown) {
    err.value = e instanceof Error ? e.message : '載入失敗'
  } finally {
    loading.value = false
  }
}

function openCreateModal() {
  err.value = null
  createRedirectNotice.value = ''
  createForm.value = {
    diseaseProgramId: programId.value === '' ? '' : programId.value,
    patientName: '',
    chartNumber: '',
    phone1: '',
  }
  createModalOpen.value = true
}

function closeCreateModal() {
  createModalOpen.value = false
}

function setActiveTab(t: 'tracking' | 'case' | 'opd' | 'plan') {
  activeTab.value = t
  document.querySelectorAll('#caseListTabs [data-tab]').forEach((btn) => {
    const el = btn as HTMLElement
    if (el.dataset.tab === t) el.classList.add('active')
    else el.classList.remove('active')
  })
}

async function submitCreateCase() {
  const rawPid = createForm.value.diseaseProgramId
  const diseaseProgramId =
    typeof rawPid === 'number' ? rawPid : rawPid === '' ? NaN : Number(rawPid)
  if (!Number.isFinite(diseaseProgramId) || diseaseProgramId <= 0) {
    err.value = '請選擇案件類別（疾病計畫）'
    return
  }
  const name = createForm.value.patientName.trim()
  if (!name) {
    err.value = '請填寫姓名'
    return
  }
  createSaving.value = true
  err.value = null
  createRedirectNotice.value = ''
  try {
    await fetchJson<CaseDetail>('/api/cases', {
      method: 'POST',
      body: JSON.stringify({
        diseaseProgramId,
        patientName: name,
        chartNumber: createForm.value.chartNumber.trim() || null,
        phone1: createForm.value.phone1.trim() || null,
      }),
    })
    const wasCaseTab = activeTab.value === 'case'
    closeCreateModal()
    if (wasCaseTab) {
      setActiveTab('tracking')
      createRedirectNotice.value =
        '已建立個案（待收案）。已切換至「追蹤紀錄」以顯示新筆；收案後將出現於「個案管理」。'
      window.setTimeout(() => {
        createRedirectNotice.value = ''
      }, 10000)
    } else {
      await loadCases()
    }
  } catch (e: unknown) {
    err.value = e instanceof Error ? e.message : '新增個案失敗'
  } finally {
    createSaving.value = false
  }
}

/** 載入個案詳情與病程／訪視清單；不變更 modalTab、訪視表單（供儲存收案後同步用） */
async function fetchAndApplyModalCase(id: number) {
  const d = await fetchJson<CaseDetail>(`/api/cases/${id}`)
  modalCase.value = d
  if (modalCase.value) {
    modalCase.value.enrolledAt = isoToDatetimeLocal(modalCase.value.enrolledAt) || null
    modalCase.value.closedAt = isoToDatetimeLocal(modalCase.value.closedAt) || null
    modalCase.value.followUpDate = isoToDatetimeLocal(modalCase.value.followUpDate) || null
    modalCase.value.closedReasonCode = modalCase.value.closedReasonCode ?? ''
    const parsed = parseRejectReasonsFromJson(modalCase.value.rejectReasonsJson)
    Object.assign(modalRejectReasonFlags, parsed.flags)
    modalRejectReasonNote.value = parsed.note
  }
  modalVisits.value = await fetchJson<VisitDto[]>(`/api/cases/${id}/visits`)
  modalEncounters.value = await fetchJson<EncounterDto[]>(`/api/cases/${id}/encounters`)
}

async function openCase(id: number) {
  modalOpen.value = true
  modalTab.value = 'basic'
  await fetchAndApplyModalCase(id)
}

function closeModal() {
  modalOpen.value = false
  modalCase.value = null
  modalTab.value = 'basic'
  Object.assign(modalRejectReasonFlags, defaultRejectReasonFlags())
  modalRejectReasonNote.value = ''
  modalVisits.value = []
  modalEncounters.value = []
  resetVisitForm()
}

function showCaseManageButton(c: CaseRow) {
  return c.status === 'Enrolled'
}

function isoToDatetimeLocal(iso: string | null | undefined): string {
  if (!iso) return ''
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return ''
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

function datetimeLocalToIso(s: string): string | undefined {
  const t = s?.trim()
  if (!t) return undefined
  const d = new Date(t)
  if (Number.isNaN(d.getTime())) return undefined
  return d.toISOString()
}

function resetVisitForm() {
  visitEditingId.value = null
  visitForm.value = {
    visitDate: isoToDatetimeLocal(new Date().toISOString()) || '',
    visitMode: 'InPerson',
    phase: 'PreDischarge',
    scheduleNextFollowUp: false,
    nextFollowUpAt: '',
    intervieweesJson: '',
    primaryCaregiver: '',
    assessmentPayloadJson: '',
  }
}

function openVisitEditScreen() {
  resetVisitForm()
  modalTab.value = 'visit'
}

const visitModeValues: VisitModeStr[] = ['InPerson', 'Phone', 'Other']
const visitPhaseValues: VisitPhaseStr[] = [
  'PreDischarge',
  'PostDischarge30d',
  'PostDischarge90d',
  'Other',
]

function loadVisitForEdit(v: VisitDto) {
  visitEditingId.value = v.id
  visitForm.value = {
    visitDate: isoToDatetimeLocal(v.visitDate) || '',
    visitMode: visitModeValues.includes(v.visitMode as VisitModeStr)
      ? (v.visitMode as VisitModeStr)
      : 'InPerson',
    phase: visitPhaseValues.includes(v.phase as VisitPhaseStr)
      ? (v.phase as VisitPhaseStr)
      : 'Other',
    scheduleNextFollowUp: v.scheduleNextFollowUp,
    nextFollowUpAt: v.nextFollowUpAt ? isoToDatetimeLocal(v.nextFollowUpAt) || '' : '',
    intervieweesJson: v.intervieweesJson ?? '',
    primaryCaregiver: v.primaryCaregiver ?? '',
    assessmentPayloadJson: v.assessmentPayloadJson ?? '',
  }
  modalTab.value = 'visit'
}

function backToCourseFromVisit() {
  resetVisitForm()
  modalTab.value = 'course'
}

async function submitVisitRecord() {
  if (!modalCase.value) return
  visitFormSaving.value = true
  err.value = null
  try {
    const vd = datetimeLocalToIso(visitForm.value.visitDate) ?? new Date().toISOString()
    const nfu = datetimeLocalToIso(visitForm.value.nextFollowUpAt ?? '')
    const payload = {
      visitDate: vd,
      visitMode: visitForm.value.visitMode,
      phase: visitForm.value.phase,
      scheduleNextFollowUp: visitForm.value.scheduleNextFollowUp,
      nextFollowUpAt: visitForm.value.scheduleNextFollowUp ? nfu ?? null : null,
      intervieweesJson: visitForm.value.intervieweesJson.trim() || null,
      primaryCaregiver: visitForm.value.primaryCaregiver.trim() || null,
      assessmentPayloadJson: visitForm.value.assessmentPayloadJson.trim() || null,
    }
    const cid = modalCase.value.id
    const editId = visitEditingId.value
    if (editId != null) {
      await fetchJson(`/api/cases/${cid}/visits/${editId}`, {
        method: 'PATCH',
        body: JSON.stringify(payload),
      })
    } else {
      await fetchJson<VisitDto>(`/api/cases/${cid}/visits`, {
        method: 'POST',
        body: JSON.stringify(payload),
      })
    }
    modalVisits.value = await fetchJson<VisitDto[]>(`/api/cases/${cid}/visits`)
    modalTab.value = 'course'
    resetVisitForm()
  } catch (e: unknown) {
    err.value = e instanceof Error ? e.message : '儲存訪視失敗'
  } finally {
    visitFormSaving.value = false
  }
}

async function openStatusModal(c: CaseRow) {
  err.value = null
  statusModalLoading.value = true
  statusModalOpen.value = true
  statusForm.value = null
  try {
    const d = await fetchJson<CaseDetail>(`/api/cases/${c.id}`)
    statusForm.value = {
      id: d.id,
      enrollmentNumber: d.enrollmentNumber,
      patientName: d.patientName,
      chartNumber: d.chartNumber,
      intakeReplyStatus: d.intakeReplyStatus || 'PendingIntake',
      intakeReplyNote: d.intakeReplyNote ?? '',
      enrolledAtLocal: isoToDatetimeLocal(d.enrolledAt),
    }
  } catch (e: unknown) {
    statusModalOpen.value = false
    err.value = e instanceof Error ? e.message : '無法載入個案'
  } finally {
    statusModalLoading.value = false
  }
}

function closeStatusModal() {
  statusModalOpen.value = false
  statusForm.value = null
}

async function submitStatusChange() {
  const f = statusForm.value
  if (!f) return
  intakeBusyId.value = f.id
  err.value = null
  try {
    const body: Record<string, unknown> = {
      intakeReplyStatus: f.intakeReplyStatus,
      intakeReplyNote: f.intakeReplyNote.trim() || null,
    }
    if (f.intakeReplyStatus === 'Enrolled') {
      body.enrolledAt = datetimeLocalToIso(f.enrolledAtLocal) ?? new Date().toISOString()
    }
    if (f.intakeReplyStatus === 'NotEligible') {
      const note = f.intakeReplyNote.trim()
      body.rejectReasonsJson = JSON.stringify({
        reasons: ['NOT_ELIGIBLE' as const],
        note: note || '不符合收案條件',
      })
    }
    await fetchJson(`/api/cases/${f.id}`, {
      method: 'PATCH',
      body: JSON.stringify(body),
    })
    closeStatusModal()
    await loadCases()
  } catch (e: unknown) {
    err.value = e instanceof Error ? e.message : '更新狀態失敗'
  } finally {
    intakeBusyId.value = null
  }
}

async function saveCasePatch() {
  if (!modalCase.value) return
  saving.value = true
  try {
    await fetchJson(`/api/cases/${modalCase.value.id}`, {
      method: 'PATCH',
      body: JSON.stringify({
        status: modalCase.value.status,
        enrolledAt: datetimeLocalToIso(modalCase.value.enrolledAt ?? '') ?? null,
        closedAt: datetimeLocalToIso(modalCase.value.closedAt ?? '') ?? null,
        closedReasonCode: modalCase.value.closedReasonCode?.trim() || null,
        rejectReasonsJson:
          modalCase.value.status === 'Rejected'
            ? serializeRejectReasonsPayload(modalRejectReasonFlags, modalRejectReasonNote.value)
            : null,
        patientName: modalCase.value.patientName,
        chartNumber: modalCase.value.chartNumber,
        phone1: modalCase.value.phone1,
        phone2: modalCase.value.phone2,
        address: modalCase.value.address,
        caseManagerName: modalCase.value.caseManagerName,
        enrollingPhysicianName: modalCase.value.enrollingPhysicianName,
        defaultReportingPhysicianName: modalCase.value.defaultReportingPhysicianName,
        indicatorStatistics: modalCase.value.indicatorStatistics,
        followUpFlag: modalCase.value.followUpFlag,
        followUpDate: datetimeLocalToIso(modalCase.value.followUpDate ?? '') ?? null,
        followUpNote: modalCase.value.followUpNote,
        otherNote: modalCase.value.otherNote,
      }),
    })
    await loadCases()
    const cid = modalCase.value.id
    await fetchAndApplyModalCase(cid)
  } catch (e: unknown) {
    err.value = e instanceof Error ? e.message : '儲存失敗'
  } finally {
    saving.value = false
  }
}

/** 案件狀態改為「結案」且尚未填結案時間時，預設帶入目前時間（本地） */
watch(
  () => modalCase.value?.status,
  (next, prev) => {
    if (!modalOpen.value || !modalCase.value) return
    if (next === 'Closed' && prev !== 'Closed' && !String(modalCase.value.closedAt ?? '').trim()) {
      modalCase.value.closedAt = isoToDatetimeLocal(new Date().toISOString())
    }
  },
)

const tabHint = computed(() => {
  if (activeTab.value === 'case')
    return '（預設列已收案；可依個案狀態篩選；待收案請至「追蹤紀錄」確認收案）'
  if (activeTab.value === 'opd') return '（門診紀錄：MVP 顯示與追蹤紀錄相同列表）'
  if (activeTab.value === 'plan') return '（追蹤計畫：可依出院里程碑擴充）'
  if (activeTab.value === 'tracking')
    return '（個管／管理員可變更回覆狀態；住院／門診篩選依就醫紀錄就診日）'
  return ''
})

onMounted(async () => {
  document.querySelectorAll('#caseListTabs [data-tab]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const t = (btn as HTMLElement).dataset.tab as typeof activeTab.value
      setActiveTab(t)
    })
  })
  await loadPrograms()
  await loadCases()
})

function clearTrackingFilters() {
  replyStatus.value = ''
  filterChartNumber.value = ''
  filterPatientName.value = ''
  filterAdmissionFrom.value = ''
  filterAdmissionTo.value = ''
  filterOpdFrom.value = ''
  filterOpdTo.value = ''
}

watch(
  [
    programId,
    status,
    replyStatus,
    activeTab,
    filterChartNumber,
    filterPatientName,
    filterAdmissionFrom,
    filterAdmissionTo,
    filterOpdFrom,
    filterOpdTo,
  ],
  () => {
    page.value = 1
    loadCases()
  },
)
</script>

<template>
  <div class="crm-root">
    <p v-if="err" class="alert alert-danger">{{ err }}</p>
    <p v-if="createRedirectNotice" class="alert alert-success py-2 mb-3">{{ createRedirectNotice }}</p>
    <div class="row g-2 mb-3 align-items-end">
      <div class="col-md-3">
        <label class="form-label">案件類別</label>
        <select v-model="programId" class="form-select form-select-sm">
          <option value="">全部</option>
          <option v-for="p in programs" :key="p.id" :value="p.id">{{ p.name }}</option>
        </select>
      </div>
      <div v-if="activeTab === 'tracking'" class="col-md-3">
        <label class="form-label">回覆狀態</label>
        <select v-model="replyStatus" class="form-select form-select-sm">
          <option value="">全部</option>
          <option value="Enrolled">收案</option>
          <option value="PendingIntake">待收案</option>
          <option value="NotEligible">不符合收案條件</option>
          <option value="Other">其他</option>
        </select>
      </div>
      <div v-else class="col-md-3">
        <label class="form-label">個案狀態</label>
        <select v-model="status" class="form-select form-select-sm">
          <option value="">全部</option>
          <option value="PendingIntake">待收案</option>
          <option value="Enrolled">收案</option>
          <option value="Closed">結案</option>
          <option value="Rejected">不收案</option>
        </select>
      </div>
      <div class="col-md-4 d-flex flex-wrap justify-content-between align-items-end gap-2">
        <span class="crm-muted">子頁籤：{{ activeTab }} {{ tabHint }}</span>
        <button
          v-if="caseStaff && activeTab !== 'case'"
          type="button"
          class="btn btn-sm btn-primary"
          @click="openCreateModal"
        >
          手動新增
        </button>
      </div>
    </div>

    <div
      v-if="activeTab === 'tracking' || activeTab === 'case'"
      class="row g-2 mb-3 align-items-end crm-tracking-filters"
    >
      <div class="col-xl-2 col-md-4 col-sm-6">
        <label class="form-label">病歷號</label>
        <input
          v-model="filterChartNumber"
          type="search"
          class="form-control form-control-sm"
          placeholder="部分比對"
          autocomplete="off"
        />
      </div>
      <div class="col-xl-2 col-md-4 col-sm-6">
        <label class="form-label">姓名</label>
        <input
          v-model="filterPatientName"
          type="search"
          class="form-control form-control-sm"
          placeholder="部分比對"
          autocomplete="off"
        />
      </div>
      <div class="col-xl-2 col-md-4 col-sm-6">
        <label class="form-label">住院起日</label>
        <input v-model="filterAdmissionFrom" type="date" class="form-control form-control-sm" />
      </div>
      <div class="col-xl-2 col-md-4 col-sm-6">
        <label class="form-label">住院迄日</label>
        <input v-model="filterAdmissionTo" type="date" class="form-control form-control-sm" />
      </div>
      <div class="col-xl-2 col-md-4 col-sm-6">
        <label class="form-label">門診日起</label>
        <input v-model="filterOpdFrom" type="date" class="form-control form-control-sm" />
      </div>
      <div class="col-xl-2 col-md-4 col-sm-6">
        <label class="form-label">門診日迄</label>
        <input v-model="filterOpdTo" type="date" class="form-control form-control-sm" />
      </div>
      <div class="col-12 col-xl-auto">
        <button type="button" class="btn btn-sm btn-outline-secondary" @click="clearTrackingFilters">
          清除篩選
        </button>
      </div>
    </div>

    <div v-if="activeTab === 'tracking' || activeTab === 'case'" class="mb-3">
      <div class="card border-primary mb-2">
        <div class="card-header py-2 bg-light small"><strong>臨床符合條件</strong></div>
        <div class="card-body py-2 small">
          <p v-if="programId === ''" class="text-muted mb-2">
            目前為「全部」案件類別時，下列依計畫分別列出；選定單一案件類別後僅顯示該計畫之臨床條件。
          </p>
          <template v-for="block in clinicalCriteriaBlocks" :key="'clin-' + block.programName">
            <h6 v-if="programId === ''" class="text-secondary mt-2 mb-1">{{ block.programName }}</h6>
            <ul v-if="block.items.length" class="mb-2 ps-3">
              <li v-for="(it, idx) in block.items" :key="'clin-' + it.code + idx">{{ it.text }}</li>
            </ul>
            <p v-else class="text-muted mb-2">（{{ block.programName }} 尚未設定臨床符合條件）</p>
          </template>
        </div>
      </div>

      <div class="form-check mb-2">
        <input
          id="crmShowProgramIntake"
          v-model="showProgramIntakeConditions"
          type="checkbox"
          class="form-check-input"
        />
        <label class="form-check-label" for="crmShowProgramIntake">顯示專案收案條件</label>
      </div>
      <div v-if="showProgramIntakeConditions" class="card border-secondary mt-2">
        <div class="card-header py-2 bg-light small"><strong>專案收案條件</strong></div>
        <div class="card-body py-2 small">
          <p class="text-muted mb-2">
            屬於認證／追蹤計畫行政與流程面之收案要件（與臨床診斷條件分開維護）。
          </p>
          <template v-for="block in programCriteriaBlocks" :key="'prog-' + block.programName">
            <h6 v-if="programId === ''" class="text-secondary mt-2 mb-1">{{ block.programName }}</h6>
            <ul v-if="block.items.length" class="mb-2 ps-3">
              <li v-for="(it, idx) in block.items" :key="'prog-' + it.code + idx">{{ it.text }}</li>
            </ul>
            <p v-else class="text-muted mb-2">（{{ block.programName }} 尚未設定專案收案條件）</p>
          </template>
        </div>
      </div>
    </div>

    <div :class="activeTab === 'tracking' || activeTab === 'case' ? 'card mb-3' : ''">
      <div
        v-if="activeTab === 'tracking' || activeTab === 'case'"
        class="card-header py-2 d-flex justify-content-between align-items-center flex-wrap gap-2"
      >
        <div class="flex-grow-1 min-w-0">
          <strong>{{ activeTab === 'tracking' ? '符合條件清單' : '個案清單' }}</strong>
          <span v-if="activeTab === 'tracking'" class="small text-muted ms-2 d-none d-xl-inline">
            依上方篩選條件列出；是否「符合收案條件」之細部邏輯後續規劃（可銜接規則引擎／HIS）。
          </span>
          <span v-else class="small text-muted ms-2 d-none d-xl-inline">
            僅列已收案；臨床／專案收案條件供對照。
          </span>
        </div>
        <div class="d-flex align-items-center gap-2 flex-wrap">
          <button
            v-if="caseStaff && activeTab === 'case'"
            type="button"
            class="btn btn-sm btn-primary"
            @click="openCreateModal"
          >
            手動新增
          </button>
          <span class="badge bg-secondary">共 {{ totalCount }} 筆</span>
        </div>
      </div>
      <div :class="activeTab === 'tracking' || activeTab === 'case' ? 'card-body p-0' : ''">
        <div
          v-if="loading"
          class="text-muted"
          :class="{ 'p-3': activeTab === 'tracking' || activeTab === 'case' }"
        >
          載入中…
        </div>
        <div v-else class="table-responsive">
      <table class="table table-sm table-hover align-middle">
        <thead class="table-light">
          <tr v-if="activeTab === 'tracking'">
            <th style="min-width: 8.5rem">
              收案編號
              <div class="fw-normal small text-muted mt-1">EHR／報告／病人首頁</div>
            </th>
            <th>病歷號／姓名</th>
            <th>性別／年齡</th>
            <th>病人來源<br /><span class="fw-normal small">(門、急、住)</span></th>
            <th>就診／住院日</th>
            <th>主治醫師</th>
            <th>案件類別</th>
            <th>觸發條件</th>
            <th>註記人員</th>
            <th>照護備註</th>
            <th>產生時間</th>
            <th v-if="caseStaff" class="text-nowrap">回覆狀態</th>
            <th class="text-nowrap">操作</th>
          </tr>
          <tr v-else-if="activeTab === 'case'">
            <th style="min-width: 8.5rem">
              收案編號
              <div class="fw-normal small text-muted mt-1">EHR／報告／病人首頁</div>
            </th>
            <th>病歷號／姓名</th>
            <th>病人來源<br /><span class="fw-normal small">(門、急、住)</span></th>
            <th>就診／住院日</th>
            <th>主治醫師</th>
            <th style="min-width: 7rem">案號／案件類別</th>
            <th>收案狀態</th>
            <th class="text-nowrap">收案時間</th>
            <th>結案資訊</th>
            <th style="min-width: 6rem">追蹤註記</th>
          </tr>
          <tr v-else>
            <th style="min-width: 8.5rem">
              收案編號
              <div class="fw-normal small text-muted mt-1">EHR／報告／病人首頁</div>
            </th>
            <th>病歷號</th>
            <th>姓名</th>
            <th>案件類別</th>
            <th>狀態</th>
            <th>追蹤</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="c in cases" :key="c.id">
            <template v-if="activeTab === 'tracking'">
              <td class="small">
                <div class="text-nowrap fw-medium">{{ c.enrollmentNumber }}</div>
                <div class="d-flex flex-wrap gap-1 mt-1" role="group" aria-label="外部捷徑">
                  <template v-for="h in [externalShortcutHrefs(c)]" :key="'ext-' + c.id">
                    <a
                      v-if="h.ehr"
                      class="btn btn-sm btn-outline-primary rounded-circle px-0 crm-ext-round"
                      :href="h.ehr"
                      target="_blank"
                      rel="noopener noreferrer"
                      >EHR</a
                    >
                    <button
                      v-else
                      type="button"
                      class="btn btn-sm btn-outline-primary rounded-circle px-0 crm-ext-round"
                      disabled
                      title="請設定 __crmConfig.externalUrls.ehr"
                    >
                      EHR
                    </button>
                    <a
                      v-if="h.report"
                      class="btn btn-sm btn-outline-success rounded-circle px-0 crm-ext-round"
                      :href="h.report"
                      target="_blank"
                      rel="noopener noreferrer"
                      >報告</a
                    >
                    <button
                      v-else
                      type="button"
                      class="btn btn-sm btn-outline-success rounded-circle px-0 crm-ext-round"
                      disabled
                      title="請設定 __crmConfig.externalUrls.report"
                    >
                      報告
                    </button>
                    <a
                      v-if="h.patientHome"
                      class="btn btn-sm btn-outline-info rounded-pill crm-ext-round-wide"
                      :href="h.patientHome"
                      target="_blank"
                      rel="noopener noreferrer"
                      >病人首頁</a
                    >
                    <button
                      v-else
                      type="button"
                      class="btn btn-sm btn-outline-info rounded-pill crm-ext-round-wide"
                      disabled
                      title="請設定 __crmConfig.externalUrls.patientHome"
                    >
                      病人首頁
                    </button>
                  </template>
                </div>
              </td>
              <td class="small">
                <div>{{ c.chartNumber || '—' }}</div>
                <div class="text-muted">{{ c.patientName || '—' }}</div>
              </td>
              <td class="small text-nowrap">{{ formatGenderAge(c.patientSnapshotJson) }}</td>
              <td class="text-center text-nowrap">{{ formatEncounterSourceShort(c.latestEncounterSource) }}</td>
              <td class="small text-nowrap">{{ formatEncounterPeriod(c) }}</td>
              <td class="small">{{ formatAttendingPhysician(c) }}</td>
              <td>
                <span class="badge badge-program" :class="programBadgeClass(c.programCode)">{{ c.programName }}</span>
              </td>
              <td class="small text-break" style="max-width: 10rem">{{ formatTriggerCondition(c) }}</td>
              <td class="small">{{ c.caseManagerName?.trim() || '—' }}</td>
              <td class="small text-break" style="max-width: 10rem">{{ c.followUpNote?.trim() || '—' }}</td>
              <td class="small text-nowrap text-muted">{{ formatDateTimeZh(c.createdAt) }}</td>
              <td v-if="caseStaff" class="text-nowrap">
                <button
                  type="button"
                  class="btn btn-sm btn-outline-secondary"
                  :disabled="statusModalLoading || intakeBusyId === c.id"
                  @click="openStatusModal(c)"
                >
                  變更
                </button>
              </td>
              <td class="text-nowrap">
                <button
                  v-if="showCaseManageButton(c)"
                  type="button"
                  class="btn btn-sm btn-outline-primary"
                  @click="openCase(c.id)"
                >
                  個管紀錄
                </button>
                <span v-else class="text-muted small">—</span>
              </td>
            </template>
            <template v-else-if="activeTab === 'case'">
              <td class="small">
                <div class="text-nowrap fw-medium">{{ c.enrollmentNumber }}</div>
                <div class="d-flex flex-wrap gap-1 mt-1" role="group" aria-label="外部捷徑">
                  <template v-for="h in [externalShortcutHrefs(c)]" :key="'ext-' + c.id">
                    <a
                      v-if="h.ehr"
                      class="btn btn-sm btn-outline-primary rounded-circle px-0 crm-ext-round"
                      :href="h.ehr"
                      target="_blank"
                      rel="noopener noreferrer"
                      >EHR</a
                    >
                    <button
                      v-else
                      type="button"
                      class="btn btn-sm btn-outline-primary rounded-circle px-0 crm-ext-round"
                      disabled
                      title="請設定 __crmConfig.externalUrls.ehr"
                    >
                      EHR
                    </button>
                    <a
                      v-if="h.report"
                      class="btn btn-sm btn-outline-success rounded-circle px-0 crm-ext-round"
                      :href="h.report"
                      target="_blank"
                      rel="noopener noreferrer"
                      >報告</a
                    >
                    <button
                      v-else
                      type="button"
                      class="btn btn-sm btn-outline-success rounded-circle px-0 crm-ext-round"
                      disabled
                      title="請設定 __crmConfig.externalUrls.report"
                    >
                      報告
                    </button>
                    <a
                      v-if="h.patientHome"
                      class="btn btn-sm btn-outline-info rounded-pill crm-ext-round-wide"
                      :href="h.patientHome"
                      target="_blank"
                      rel="noopener noreferrer"
                      >病人首頁</a
                    >
                    <button
                      v-else
                      type="button"
                      class="btn btn-sm btn-outline-info rounded-pill crm-ext-round-wide"
                      disabled
                      title="請設定 __crmConfig.externalUrls.patientHome"
                    >
                      病人首頁
                    </button>
                  </template>
                </div>
              </td>
              <td class="small">
                <div>{{ c.chartNumber || '—' }}</div>
                <div class="text-muted">{{ c.patientName || '—' }}</div>
              </td>
              <td class="text-center text-nowrap">{{ formatEncounterSourceShort(c.latestEncounterSource) }}</td>
              <td class="small text-nowrap">{{ formatEncounterPeriod(c) }}</td>
              <td class="small">{{ formatAttendingPhysician(c) }}</td>
              <td class="small">
                <div class="mb-1">
                  <button
                    v-if="showCaseManageButton(c)"
                    type="button"
                    class="btn btn-link p-0 text-start text-decoration-underline small crm-case-chart-link"
                    title="開啟個管紀錄"
                    @click="openCase(c.id)"
                  >
                    案號 {{ c.chartNumber?.trim() || c.enrollmentNumber }}
                  </button>
                  <span v-else class="text-muted small">案號 {{ c.chartNumber?.trim() || '—' }}</span>
                </div>
                <span class="badge badge-program" :class="programBadgeClass(c.programCode)">{{ c.programName }}</span>
              </td>
              <td class="small text-nowrap">{{ statusLabel[c.status] ?? c.status }}</td>
              <td class="small text-nowrap text-muted">{{ c.enrolledAt ? formatDateTimeZh(c.enrolledAt) : '—' }}</td>
              <td class="small text-break" style="max-width: 9rem">{{ formatCloseInfo(c) }}</td>
              <td class="small text-break" style="max-width: 10rem">{{ formatTrackingNoteColumn(c) }}</td>
            </template>
            <template v-else>
              <td class="small">
                <div class="text-nowrap fw-medium">{{ c.enrollmentNumber }}</div>
                <div class="d-flex flex-wrap gap-1 mt-1" role="group" aria-label="外部捷徑">
                  <template v-for="h in [externalShortcutHrefs(c)]" :key="'ext-' + c.id">
                    <a
                      v-if="h.ehr"
                      class="btn btn-sm btn-outline-primary rounded-circle px-0 crm-ext-round"
                      :href="h.ehr"
                      target="_blank"
                      rel="noopener noreferrer"
                      >EHR</a
                    >
                    <button
                      v-else
                      type="button"
                      class="btn btn-sm btn-outline-primary rounded-circle px-0 crm-ext-round"
                      disabled
                      title="請設定 __crmConfig.externalUrls.ehr"
                    >
                      EHR
                    </button>
                    <a
                      v-if="h.report"
                      class="btn btn-sm btn-outline-success rounded-circle px-0 crm-ext-round"
                      :href="h.report"
                      target="_blank"
                      rel="noopener noreferrer"
                      >報告</a
                    >
                    <button
                      v-else
                      type="button"
                      class="btn btn-sm btn-outline-success rounded-circle px-0 crm-ext-round"
                      disabled
                      title="請設定 __crmConfig.externalUrls.report"
                    >
                      報告
                    </button>
                    <a
                      v-if="h.patientHome"
                      class="btn btn-sm btn-outline-info rounded-pill crm-ext-round-wide"
                      :href="h.patientHome"
                      target="_blank"
                      rel="noopener noreferrer"
                      >病人首頁</a
                    >
                    <button
                      v-else
                      type="button"
                      class="btn btn-sm btn-outline-info rounded-pill crm-ext-round-wide"
                      disabled
                      title="請設定 __crmConfig.externalUrls.patientHome"
                    >
                      病人首頁
                    </button>
                  </template>
                </div>
              </td>
              <td>{{ c.chartNumber }}</td>
              <td>{{ c.patientName }}</td>
              <td>
                <span class="badge badge-program" :class="programBadgeClass(c.programCode)">{{ c.programName }}</span>
              </td>
              <td>{{ statusLabel[c.status] ?? c.status }}</td>
              <td>{{ c.followUpFlag ? '是' : '否' }}</td>
              <td class="text-nowrap">
                <button
                  v-if="showCaseManageButton(c)"
                  type="button"
                  class="btn btn-sm btn-outline-primary"
                  @click="openCase(c.id)"
                >
                  個管紀錄
                </button>
                <span v-else class="text-muted small">—</span>
              </td>
            </template>
          </tr>
        </tbody>
      </table>
        </div>
      </div>
    </div>
    <p v-if="activeTab !== 'tracking' && activeTab !== 'case'" class="crm-muted">共 {{ totalCount }} 筆</p>

    <!-- Modal -->
    <div v-if="modalOpen && modalCase" class="modal d-block" tabindex="-1" style="background: rgba(0,0,0,.4)">
      <div class="modal-dialog modal-xl modal-dialog-scrollable">
        <div class="modal-content">
          <div class="modal-header">
            <h5 class="modal-title">編輯 {{ modalCase.programName }} 個管紀錄</h5>
            <button type="button" class="btn-close" @click="closeModal"></button>
          </div>
          <div class="modal-body">
            <div class="mb-2 small text-muted">
              收案編號：{{ modalCase.enrollmentNumber }} ｜ 捷徑：EHR、報告、病人首頁等（MVP 占位）
            </div>

            <div class="card border-secondary mb-3">
              <div class="card-header py-2 bg-light small">
                <strong>病人資訊(收案編號: {{ modalCase.enrollmentNumber }})</strong>
              </div>
              <div class="card-body py-3">
                <div class="row g-2">
                  <div class="col-md-4">
                    <label class="form-label">病人姓名</label>
                    <input v-model="modalCase.patientName" class="form-control form-control-sm" autocomplete="name" />
                  </div>
                  <div class="col-md-4">
                    <label class="form-label">病歷號</label>
                    <input v-model="modalCase.chartNumber" class="form-control form-control-sm" autocomplete="off" />
                  </div>
                  <div class="col-md-4">
                    <label class="form-label">性別／年齡</label>
                    <div class="form-control form-control-sm bg-light small mb-0 py-2">
                      {{ formatGenderAge(modalCase.patientSnapshotJson) }}
                    </div>
                    <div class="form-text">EMR 快照唯讀</div>
                  </div>
                  <div class="col-md-4">
                    <label class="form-label">電話</label>
                    <input v-model="modalCase.phone1" type="tel" class="form-control form-control-sm" autocomplete="tel" />
                  </div>
                  <div class="col-md-4">
                    <label class="form-label">電話（備）</label>
                    <input v-model="modalCase.phone2" type="tel" class="form-control form-control-sm" />
                  </div>
                  <div class="col-md-4">
                    <label class="form-label">診斷日</label>
                    <div class="form-control form-control-sm bg-light small mb-0 py-2">
                      {{ formatDiagnosisDateFromSnapshot(modalCase.patientSnapshotJson) }}
                    </div>
                    <div class="form-text">快照 JSON 之診斷日欄位</div>
                  </div>
                  <div class="col-12">
                    <label class="form-label">收案條件</label>
                    <div class="small border rounded p-2 bg-light">
                      <template v-if="modalClinicalCriteriaTexts.length || modalProgramCriteriaTexts.length">
                        <div v-if="modalClinicalCriteriaTexts.length" class="mb-2">
                          <div class="text-secondary fw-semibold">臨床符合條件</div>
                          <ul class="mb-0 ps-3">
                            <li v-for="(t, i) in modalClinicalCriteriaTexts" :key="'mcl-' + i">{{ t }}</li>
                          </ul>
                        </div>
                        <div v-if="modalProgramCriteriaTexts.length">
                          <div class="text-secondary fw-semibold">專案收案條件</div>
                          <ul class="mb-0 ps-3">
                            <li v-for="(t, i) in modalProgramCriteriaTexts" :key="'mpr-' + i">{{ t }}</li>
                          </ul>
                        </div>
                      </template>
                      <p v-else class="text-muted mb-0">—</p>
                    </div>
                    <div class="form-text">依案件類別之計畫 metadata</div>
                  </div>
                </div>
              </div>
            </div>

            <ul class="nav nav-tabs mb-3">
              <li class="nav-item">
                <button class="nav-link" :class="{ active: modalTab === 'basic' }" type="button" @click="modalTab = 'basic'">收案基本資料</button>
              </li>
              <li class="nav-item">
                <button class="nav-link" :class="{ active: modalTab === 'course' }" type="button" @click="modalTab = 'course'">病程紀錄</button>
              </li>
              <li class="nav-item">
                <button
                  class="nav-link"
                  :class="{ active: modalTab === 'visit' }"
                  type="button"
                  @click="openVisitEditScreen"
                >
                  訪視紀錄
                </button>
              </li>
            </ul>

            <div v-show="modalTab === 'basic'">
              <div class="row g-2 mb-3">
                <div class="col-md-4">
                  <label class="form-label">個管師</label>
                  <input v-model="modalCase.caseManagerName" class="form-control form-control-sm" />
                </div>
                <div class="col-md-4">
                  <label class="form-label">收案醫師</label>
                  <input v-model="modalCase.enrollingPhysicianName" class="form-control form-control-sm" />
                </div>
                <div class="col-md-4">
                  <label class="form-label">預設填報醫師</label>
                  <input v-model="modalCase.defaultReportingPhysicianName" class="form-control form-control-sm" />
                </div>
                <div class="col-12">
                  <label class="form-label">地址</label>
                  <input v-model="modalCase.address" class="form-control form-control-sm" />
                </div>
                <div class="col-md-3 form-check ms-2">
                  <input id="ind" v-model="modalCase.indicatorStatistics" type="checkbox" class="form-check-input" />
                  <label for="ind" class="form-check-label">指標統計</label>
                </div>
                <div class="col-md-3 form-check">
                  <input id="fu" v-model="modalCase.followUpFlag" type="checkbox" class="form-check-input" />
                  <label for="fu" class="form-check-label">追蹤</label>
                </div>
                <div class="col-md-4">
                  <label class="form-label">追蹤日期</label>
                  <input v-model="modalCase.followUpDate" type="datetime-local" class="form-control form-control-sm" />
                </div>
                <div class="col-12">
                  <label class="form-label">追蹤備註</label>
                  <textarea v-model="modalCase.followUpNote" class="form-control form-control-sm" rows="2"></textarea>
                </div>
                <div class="col-12">
                  <label class="form-label">其他備註</label>
                  <textarea v-model="modalCase.otherNote" class="form-control form-control-sm" rows="2"></textarea>
                </div>
              </div>
              <hr />
              <h6 class="mb-2">收集狀態</h6>
              <div class="row g-2 align-items-end">
                <div class="col-md-4">
                  <label class="form-label">案件狀態</label>
                  <select v-model="modalCase.status" class="form-select form-select-sm">
                    <option value="PendingIntake">待收案</option>
                    <option value="Enrolled">收案</option>
                    <option value="Closed">結案</option>
                    <option value="Rejected">不收案</option>
                  </select>
                </div>
                <div class="col-md-4" v-if="modalCase.status === 'Enrolled' || modalCase.status === 'Closed'">
                  <label class="form-label">收案時間</label>
                  <input v-model="modalCase.enrolledAt" type="datetime-local" class="form-control form-control-sm" />
                </div>
              </div>
              <div v-if="modalCase.status === 'Closed'" class="border rounded p-3 bg-light mt-3">
                <h6 class="fw-semibold mb-3">結案資訊</h6>
                <div class="row g-2">
                  <div class="col-12 col-md-6">
                    <label class="form-label">結案時間</label>
                    <input v-model="modalCase.closedAt" type="datetime-local" class="form-control form-control-sm" />
                  </div>
                  <div class="col-12">
                    <label class="form-label">結案原因</label>
                    <textarea
                      v-model="modalCase.closedReasonCode"
                      class="form-control form-control-sm"
                      rows="3"
                      placeholder="請填寫結案原因代碼或簡述"
                    ></textarea>
                    <div class="form-text">可填院內結案原因代碼或文字說明。</div>
                  </div>
                </div>
              </div>
              <div v-if="modalCase.status === 'Rejected'" class="border rounded p-3 bg-light mt-3">
                <h6 class="fw-semibold mb-3">不收案原因</h6>
                <div class="row g-2">
                  <div class="col-12">
                    <div class="d-flex flex-wrap gap-3 gap-md-4">
                      <div v-for="opt in rejectReasonOptions" :key="opt.code" class="form-check">
                        <input
                          :id="'crm-reject-' + opt.code"
                          v-model="modalRejectReasonFlags[opt.code]"
                          type="checkbox"
                          class="form-check-input"
                        />
                        <label class="form-check-label" :for="'crm-reject-' + opt.code">{{ opt.label }}</label>
                      </div>
                    </div>
                  </div>
                  <div class="col-12">
                    <label class="form-label">備註</label>
                    <textarea
                      v-model="modalRejectReasonNote"
                      class="form-control form-control-sm"
                      rows="2"
                      placeholder="補充說明（選填）"
                    ></textarea>
                  </div>
                </div>
              </div>
            </div>

            <div v-show="modalTab === 'course'">
              <h6>就醫／病程清單</h6>
              <ul class="list-group mb-3">
                <li v-for="e in modalEncounters" :key="'e' + e.id" class="list-group-item small">
                  {{ e.source }} ｜ {{ e.visitedAt?.slice(0, 10) }} ｜ {{ e.department }} ｜ {{ e.diagnosisText }}
                  <span v-if="e.icdCode" class="text-muted">({{ e.icdCode }})</span>
                </li>
                <li v-if="!modalEncounters.length" class="list-group-item text-muted">尚無就醫紀錄</li>
              </ul>
              <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2">
                <h6 class="mb-0">訪視紀錄</h6>
                <button
                  v-if="caseStaff"
                  type="button"
                  class="btn btn-sm btn-outline-primary"
                  @click="openVisitEditScreen"
                >
                  新增訪視記錄
                </button>
              </div>
              <ul class="list-group mb-3">
                <li
                  v-for="v in modalVisits"
                  :key="v.id"
                  class="list-group-item small d-flex flex-wrap justify-content-between gap-2 align-items-start"
                >
                  <div class="flex-grow-1 min-w-0">
                    {{ v.visitDate?.slice(0, 10) }} ｜ {{ v.visitMode }} ｜ {{ v.phase }}
                    <pre class="mb-0 mt-1 small">{{ v.assessmentPayloadJson }}</pre>
                  </div>
                  <button
                    v-if="caseStaff"
                    type="button"
                    class="btn btn-sm btn-outline-secondary flex-shrink-0"
                    @click="loadVisitForEdit(v)"
                  >
                    修改
                  </button>
                </li>
                <li v-if="!modalVisits.length" class="list-group-item text-muted">尚無訪視資料</li>
              </ul>
            </div>

            <div v-show="modalTab === 'visit'">
              <h6 class="mb-3">訪視紀錄 — {{ visitEditingId != null ? '修改' : '新增' }}</h6>
              <p class="small text-muted mb-3">
                收案編號 {{ modalCase.enrollmentNumber }}
                <span v-if="modalCase.chartNumber">｜ 病歷號 {{ modalCase.chartNumber }}</span>
              </p>
              <div class="row g-2">
                <div class="col-md-4">
                  <label class="form-label">訪視日期時間 <span class="text-danger">*</span></label>
                  <input v-model="visitForm.visitDate" type="datetime-local" class="form-control form-control-sm" />
                </div>
                <div class="col-md-4">
                  <label class="form-label">訪視方式</label>
                  <select v-model="visitForm.visitMode" class="form-select form-select-sm">
                    <option value="InPerson">面訪</option>
                    <option value="Phone">電話</option>
                    <option value="Other">其他</option>
                  </select>
                </div>
                <div class="col-md-4">
                  <label class="form-label">追蹤階段</label>
                  <select v-model="visitForm.phase" class="form-select form-select-sm">
                    <option value="PreDischarge">出院前</option>
                    <option value="PostDischarge30d">出院後30日</option>
                    <option value="PostDischarge90d">出院後90日</option>
                    <option value="Other">其他</option>
                  </select>
                </div>
                <div class="col-12 col-md-6">
                  <div class="form-check mb-2">
                    <input
                      id="crm-visit-next"
                      v-model="visitForm.scheduleNextFollowUp"
                      type="checkbox"
                      class="form-check-input"
                    />
                    <label class="form-check-label" for="crm-visit-next">預約下次追蹤</label>
                  </div>
                  <label class="form-label">下次追蹤時間</label>
                  <input
                    v-model="visitForm.nextFollowUpAt"
                    type="datetime-local"
                    class="form-control form-control-sm"
                    :disabled="!visitForm.scheduleNextFollowUp"
                  />
                </div>
                <div class="col-md-6">
                  <label class="form-label">主要照護者</label>
                  <input v-model="visitForm.primaryCaregiver" class="form-control form-control-sm" autocomplete="off" />
                </div>
                <div class="col-12">
                  <label class="form-label">訪視對象（JSON，選填）</label>
                  <textarea
                    v-model="visitForm.intervieweesJson"
                    class="form-control form-control-sm font-monospace"
                    rows="2"
                    placeholder='例如 [{"role":"病人"}]'
                  ></textarea>
                </div>
                <div class="col-12">
                  <label class="form-label">評估／紀錄內容（JSON 或文字）</label>
                  <textarea
                    v-model="visitForm.assessmentPayloadJson"
                    class="form-control form-control-sm font-monospace"
                    rows="4"
                    placeholder="主訴、評估摘要等"
                  ></textarea>
                </div>
              </div>
              <div class="d-flex flex-wrap gap-2 mt-3">
                <button type="button" class="btn btn-outline-secondary btn-sm" @click="backToCourseFromVisit">
                  返回病程紀錄
                </button>
                <button
                  v-if="caseStaff"
                  type="button"
                  class="btn btn-primary btn-sm"
                  :disabled="visitFormSaving"
                  @click="submitVisitRecord"
                >
                  {{
                    visitFormSaving
                      ? '儲存中…'
                      : visitEditingId != null
                        ? '儲存修改'
                        : '儲存訪視紀錄'
                  }}
                </button>
              </div>
            </div>
          </div>
          <div class="modal-footer">
            <button type="button" class="btn btn-secondary" @click="closeModal">關閉</button>
            <button
              v-show="modalTab !== 'visit'"
              type="button"
              class="btn btn-primary"
              :disabled="saving"
              title="儲存收案基本資料欄位；不會關閉視窗，亦不影響訪視草稿（請至訪視分頁儲存訪視）"
              @click="saveCasePatch"
            >
              儲存收案基本資料
            </button>
          </div>
        </div>
      </div>
    </div>

    <!-- 追蹤紀錄：變更收案狀態 -->
    <div
      v-if="statusModalOpen"
      class="modal d-block"
      tabindex="-1"
      style="background: rgba(0, 0, 0, 0.45); z-index: 1060"
    >
      <div class="modal-dialog modal-lg">
        <div class="modal-content">
          <div class="modal-header">
            <h5 class="modal-title">變更回覆狀態</h5>
            <button type="button" class="btn-close" @click="closeStatusModal"></button>
          </div>
          <div v-if="statusModalLoading" class="modal-body text-muted">載入中…</div>
          <div v-else-if="statusForm" class="modal-body">
            <p class="small text-muted mb-3">
              收案編號 {{ statusForm.enrollmentNumber }}
              <span v-if="statusForm.chartNumber">｜ 病歷號 {{ statusForm.chartNumber }}</span>
              <span v-if="statusForm.patientName">｜ {{ statusForm.patientName }}</span>
            </p>
            <div class="mb-3">
              <label class="form-label">回覆狀態</label>
              <select v-model="statusForm.intakeReplyStatus" class="form-select">
                <option value="Enrolled">收案</option>
                <option value="PendingIntake">待收案</option>
                <option value="NotEligible">不符合收案條件</option>
                <option value="Other">其他</option>
              </select>
            </div>
            <div class="mb-3">
              <label class="form-label">備註</label>
              <textarea
                v-model="statusForm.intakeReplyNote"
                class="form-control"
                rows="3"
                placeholder="選填；不符合收案條件時建議簡述原因"
              ></textarea>
            </div>
            <div v-if="statusForm.intakeReplyStatus === 'Enrolled'" class="mb-3">
              <label class="form-label">收案時間</label>
              <input v-model="statusForm.enrolledAtLocal" type="datetime-local" class="form-control" />
            </div>
          </div>
          <div class="modal-footer">
            <button type="button" class="btn btn-secondary" @click="closeStatusModal">取消</button>
            <button
              type="button"
              class="btn btn-primary"
              :disabled="statusModalLoading || !statusForm || intakeBusyId != null"
              @click="submitStatusChange"
            >
              儲存狀態
            </button>
          </div>
        </div>
      </div>
    </div>

    <!-- 手動新增個案 -->
    <div
      v-if="createModalOpen"
      class="modal d-block"
      tabindex="-1"
      style="background: rgba(0, 0, 0, 0.45); z-index: 1070"
    >
      <div class="modal-dialog">
        <div class="modal-content">
          <div class="modal-header">
            <h5 class="modal-title">手動新增個案</h5>
            <button type="button" class="btn-close" @click="closeCreateModal"></button>
          </div>
          <div class="modal-body">
            <p class="small text-muted mb-3">
              建立後預設為「待收案」，收案編號由系統產生；可於追蹤紀錄變更收案狀態或開啟個管紀錄。
            </p>
            <div class="mb-3">
              <label class="form-label">案件類別 <span class="text-danger">*</span></label>
              <select v-model="createForm.diseaseProgramId" class="form-select form-select-sm">
                <option value="" disabled>請選擇</option>
                <option v-for="p in programs" :key="p.id" :value="p.id">{{ p.name }}</option>
              </select>
            </div>
            <div class="mb-3">
              <label class="form-label">姓名 <span class="text-danger">*</span></label>
              <input
                v-model="createForm.patientName"
                type="text"
                class="form-control form-control-sm"
                autocomplete="name"
              />
            </div>
            <div class="mb-3">
              <label class="form-label">病歷號</label>
              <input v-model="createForm.chartNumber" type="text" class="form-control form-control-sm" autocomplete="off" />
            </div>
            <div class="mb-0">
              <label class="form-label">電話</label>
              <input v-model="createForm.phone1" type="tel" class="form-control form-control-sm" autocomplete="tel" />
            </div>
          </div>
          <div class="modal-footer">
            <button type="button" class="btn btn-secondary" @click="closeCreateModal">取消</button>
            <button type="button" class="btn btn-primary" :disabled="createSaving" @click="submitCreateCase">
              建立
            </button>
          </div>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
/* 外部捷徑：EHR／報告為正圓；病人首頁為同高度之圓角膠囊（字較多） */
.crm-ext-round {
  width: 2.35rem;
  height: 2.35rem;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  font-size: 0.65rem;
  line-height: 1.05;
  padding: 0 !important;
  text-align: center;
}
.crm-ext-round-wide {
  height: 2.35rem;
  min-width: 4.5rem;
  max-width: 5.5rem;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  font-size: 0.62rem;
  line-height: 1.15;
  padding: 0 0.35rem !important;
  text-align: center;
}
/* 個案清單：案號連結開啟個管紀錄 */
.crm-case-chart-link {
  white-space: normal;
  word-break: break-all;
  max-width: 10rem;
}
</style>
