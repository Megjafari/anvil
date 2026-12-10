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

export function ChevronLeftIcon() {
  return (
    <Icon className="size-5">
      <path d="M12.5 4.5 7 10l5.5 5.5" />
    </Icon>
  );
}

export function ChevronDownIcon() {
  return (
    <Icon>
      <path d="m5 7.5 5 5 5-5" />
    </Icon>
  );
}

export function PlusIcon() {
  return (
    <Icon>
      <path d="M10 4.5v11M4.5 10h11" />
    </Icon>
  );
}

export function CheckIcon() {
  return (
    <Icon>
      <path d="m4.5 10.5 3.5 3.5 7.5-8" />
    </Icon>
  );
}

export function SearchIcon() {
  return (
    <Icon>
      <circle cx="9" cy="9" r="4.75" />
      <path d="m12.5 12.5 3.5 3.5" />
    </Icon>
  );
}

export function AnvilMark() {
  return (
    <svg aria-hidden="true" viewBox="0 0 24 24" className="size-5" fill="currentColor">
      <path d="M3 7h13.5c2.5 0 4.5 1.4 4.5 3.2 0 .5-.4.8-.9.8H17c-1 0-1.7.6-1.9 1.4L14.6 15h1.9a1 1 0 0 1 1 1v2a1 1 0 0 1-1 1H7.5a1 1 0 0 1-1-1v-2a1 1 0 0 1 1-1h1.9l-.5-2.6C8.6 10.6 7.6 10 6.5 10H4a1 1 0 0 1-1-1z" />
    </svg>
  );
}

export function SessionsIcon() {
  return (
    <Icon className="size-5">
      <rect x="2.5" y="3.5" width="15" height="13" rx="2.5" />
      <path d="m6 8 2.5 2L6 12M10.5 12.5H14" />
    </Icon>
  );
}

export function RepositoriesIcon() {
  return (
    <Icon className="size-5">
      <path d="M3.5 5.5A2 2 0 0 1 5.5 3.5h3l2 2h4a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2h-9a2 2 0 0 1-2-2z" />
    </Icon>
  );
}

export function MenuIcon() {
  return (
    <Icon className="size-5">
      <path d="M3.5 6h13M3.5 10h13M3.5 14h13" />
    </Icon>
  );
}

export function SidebarIcon() {
  return (
    <Icon className="size-5">
      <rect x="2.5" y="3.5" width="15" height="13" rx="2.5" />
      <path d="M7.5 3.5v13" />
    </Icon>
  );
}
