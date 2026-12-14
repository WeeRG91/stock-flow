import { onMounted, onUnmounted, ref } from 'vue'
import { useQueryClient } from '@tanstack/vue-query'
import { createInventoryConnection } from './inventoryConnection'

type ConnectionStatus =
  | 'connecting'
  | 'connected'
  | 'reconnecting'
  | 'disconnected'

export function useInventoryRealtime() {
  const queryClient = useQueryClient()
  const status = ref<ConnectionStatus>('connecting')
  const connection = createInventoryConnection()

  let disposed = false
  let retryTimer: ReturnType<typeof setTimeout> | undefined

  function refreshInventory() {
    if (disposed) return

    void Promise.all([
      queryClient.invalidateQueries({ queryKey: ['inventory'] }),
      queryClient.invalidateQueries({ queryKey: ['stock-reservations'] }),
    ]).catch((error: unknown) => {
      console.warn('Could not refresh inventory after a notification.', error)
    })
  }

  function scheduleStart() {
    if (disposed || retryTimer !== undefined) return

    retryTimer = setTimeout(() => {
      retryTimer = undefined
      if (disposed) return

      status.value = 'connecting'
      void start()
    }, 5_000)
  }

  async function start() {
    if (disposed) return

    try {
      await connection.start()

      if (!disposed) {
        status.value = 'connected'
        refreshInventory()
      }
    } catch {
      if (disposed) return

      status.value = 'disconnected'
      scheduleStart()
    }
  }

  connection.on('InventoryChanged', refreshInventory)

  connection.onreconnecting(() => {
    if (!disposed) status.value = 'reconnecting'
  })

  connection.onreconnected(() => {
    if (disposed) return

    status.value = 'connected'
    refreshInventory()
  })

  connection.onclose(() => {
    if (disposed) return

    status.value = 'disconnected'
    scheduleStart()
  })

  onMounted(() => {
    void start()
  })

  onUnmounted(() => {
    disposed = true
    clearTimeout(retryTimer)
    connection.off('InventoryChanged', refreshInventory)

    void connection.stop().catch((error: unknown) => {
      console.warn('Could not stop the inventory connection.', error)
    })
  })

  return status
}