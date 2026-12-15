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
    <svg aria-hidden="true" viewBox="0.5 1.25 22 22" className={className} fill="currentColor">
      <path d="M1 7.5C3 6.6 5 6 7 6H22V9.5H17C16.4 10.6 16 11.8 16 13L19 16.3V18.5H14.5Q12 15.5 9.5 18.5H5V16.3L8 13C8 11.8 7.8 11 7.6 10.4C5 10.4 2.6 9.2 1 7.5Z" />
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
      <circle cx="10" cy="10" r="2.5" />
      <path d="M10 2.5v2M10 15.5v2M2.5 10h2M15.5 10h2M4.7 4.7l1.4 1.4M13.9 13.9l1.4 1.4M4.7 15.3l1.4-1.4M13.9 6.1l1.4-1.4" />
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
