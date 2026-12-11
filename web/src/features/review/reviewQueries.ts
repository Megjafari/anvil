import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { addReviewComment, listReviewComments, type NewReviewComment } from "../../api/review";

export function reviewKey(sessionId: string) {
  return ["review", sessionId] as const;
}

export function useReviewComments(sessionId: string) {
  return useQuery({ queryKey: reviewKey(sessionId), queryFn: ({ signal }) => listReviewComments(sessionId, signal) });
}

export function useAddReviewComment(sessionId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (comment: NewReviewComment) => addReviewComment(sessionId, comment),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: reviewKey(sessionId) }),
  });
}
