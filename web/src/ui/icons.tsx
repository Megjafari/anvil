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

export function PencilIcon() {
  return (
    <Icon>
      <path d="M12.5 4.5l3 3M4 16l1-4 8.5-8.5 3 3L8 15z" />
    </Icon>
  );
}

export function AnvilMark({ className = "size-6" }: { readonly className?: string }) {
  return (
    <svg aria-hidden="true" viewBox="1 1.5 30 29" className={className} fill="currentColor">
      <path d="M1.5 10.5 10 8h20.5v5H23l-2.5 5 4.5 3v3.5H17.5L16 22l-1.5 2.5H7V21l4.5-3L9 13.5Z" />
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

export function DashboardIcon() {
  return (
    <Icon className="size-5">
      <rect x="3" y="3" width="6" height="8" rx="1.25" />
      <rect x="11" y="3" width="6" height="4.5" rx="1.25" />
      <rect x="11" y="9.5" width="6" height="7.5" rx="1.25" />
      <rect x="3" y="13" width="6" height="4" rx="1.25" />
    </Icon>
  );
}

export function SettingsIcon() {
  return (
    <Icon className="size-5">
      <path d="M16.05 7.92 L18.10 8.72 L18.10 11.28 L16.05 12.08 L15.75 12.81 L16.63 14.82 L14.82 16.63 L12.81 15.75 L12.08 16.05 L11.28 18.10 L8.72 18.10 L7.92 16.05 L7.19 15.75 L5.18 16.63 L3.37 14.82 L4.25 12.81 L3.95 12.08 L1.90 11.28 L1.90 8.72 L3.95 7.92 L4.25 7.19 L3.37 5.18 L5.18 3.37 L7.19 4.25 L7.92 3.95 L8.72 1.90 L11.28 1.90 L12.08 3.95 L12.81 4.25 L14.82 3.37 L16.63 5.18 L15.75 7.19Z" />
      <circle cx="10" cy="10" r="2.6" />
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
