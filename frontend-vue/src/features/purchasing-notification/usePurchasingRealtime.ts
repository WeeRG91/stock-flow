import { watch, type Ref } from 'vue'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/vue-query'

export function usePurchasingRealtime(userId: Ref<string>) {
  const queryClient = useQueryClient()

  watch(userId, (id, _previousId, onCleanup) => {
    if (!id) return

    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/purchasing')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    let disposed = false
    let retryTimer: ReturnType<typeof setTimeout> | undefined

    function refreshOrders() {
      if (disposed) return

      void queryClient.invalidateQueries({
        queryKey: ['purchase-orders'],
      }).catch((error: unknown) => {
        console.warn('Could not refresh purchase orders.', error)
      })
    }

    function refreshInbox() {
      if (disposed) return

      void queryClient.invalidateQueries({
        queryKey: ['purchasing-notifications', id],
      }).catch((error: unknown) => {
        console.warn('Could not refresh purchasing notifications.', error)
      })
    }

    function refreshAfterConnect() {
      refreshOrders()
      refreshInbox()
    }

    function scheduleStart(delay: number) {
      if (disposed || retryTimer !== undefined) return

      retryTimer = setTimeout(() => {
        retryTimer = undefined
        void start()
      }, delay)
    }

    async function start() {
      if (disposed) return

      try {
        await connection.start()
        refreshAfterConnect()
      } catch {
        scheduleStart(5_000)
      }
    }

    connection.on('PurchasingChanged', refreshOrders)
    connection.on('PurchasingNotificationsChanged', refreshInbox)
    connection.onreconnected(refreshAfterConnect)
    connection.onclose(() => scheduleStart(5_000))

    onCleanup(() => {
      disposed = true
      clearTimeout(retryTimer)

      connection.off('PurchasingChanged', refreshOrders)
      connection.off('PurchasingNotificationsChanged', refreshInbox)

      void connection.stop().catch((error: unknown) => {
        console.warn('Could not stop the purchasing connection.', error)
      })
    })

    scheduleStart(0)
  }, { immediate: true })
}