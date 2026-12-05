import type { ReactNode } from "react";

function Icon({ children, className = "size-4" }: { readonly children: ReactNode; readonly className?: string }) {
  return (
    <svg
      aria-hidden="true"
      viewBox="0 0 20 20"
      className={className}
      fill="none"
      stroke="currentColor"
      strokeWidth="1.75"
      strokeLinecap="round"
      strokeLinejoin="round"
    >
      {children}
    </svg>
  );
}

export function PlayIcon() {
  return (
    <Icon>
      <path d="M6.5 4.5v11l9-5.5z" fill="currentColor" />
    </Icon>
  );
}

export function StopIcon() {
  return (
    <Icon>
      <rect x="5.5" y="5.5" width="9" height="9" rx="1.5" fill="currentColor" />
    </Icon>
  );
}

export function TrashIcon() {
  return (
    <Icon>
      <path d="M4 6h12M8 6V4.5h4V6M5.5 6l.75 9.5h7.5L14.5 6M8.5 9v4M11.5 9v4" />
    </Icon>
  );
}

export function ChevronRightIcon() {
  return (
    <Icon className="size-5">
      <path d="M7.5 4.5 13 10l-5.5 5.5" />
    </Icon>
  );
}
