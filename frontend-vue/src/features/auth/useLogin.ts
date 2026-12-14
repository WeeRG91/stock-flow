import { useMutation, useQueryClient } from "@tanstack/vue-query";
import { login } from "./api";

export function useLogin() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: login,
    retry: false,
    gcTime: 0,
    onSuccess: async () => {
      // Re-authentication may use another account. Discard the previous
      // workspace data before refreshing the authenticated user.
      const workspaceQueries = {
        predicate: (query: { queryKey: readonly unknown[] }) =>
          query.queryKey[0] !== "auth",
      };
      await queryClient.cancelQueries(workspaceQueries);
      queryClient.removeQueries(workspaceQueries);

      await queryClient.invalidateQueries({
        queryKey: ["auth", "me"],
        exact: true,
      });
    },
  });
}
