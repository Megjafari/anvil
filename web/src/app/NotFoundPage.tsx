import { Link } from "react-router";
import { EmptyState } from "../ui/EmptyState";

export function NotFoundPage() {
  return (
    <EmptyState title="Page not found">
      <Link to="/" className="text-accent underline-offset-4 hover:underline">
        Go to sessions
      </Link>
    </EmptyState>
  );
}
