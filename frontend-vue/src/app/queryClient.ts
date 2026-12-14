import { MutationCache, QueryCache, QueryClient } from "@tanstack/vue-query";
import { ApiError } from "../lib/ApiError";

function checkSessionOnUnauthorized(error: unknown) {
  if (!(error instanceof ApiError) || error.status !== 401) return;

  // Share an in-flight session check instead of cancelling and restarting it
  // when several requests fail at the same time.
  void queryClient.invalidateQueries(
    { queryKey: ["auth", "me"], exact: true },
    { cancelRefetch: false },
  );
}

export const queryClient = new QueryClient({
  queryCache: new QueryCache({
    onError: checkSessionOnUnauthorized,
  }),
  mutationCache: new MutationCache({
    onError: checkSessionOnUnauthorized,
  }),
  defaultOptions: {
    queries: {
      retry: (failureCount, error) => {
        if (error instanceof ApiError && error.status < 500) {
          return false;
        }

        return failureCount < 1;
      },
    },
  },
});
