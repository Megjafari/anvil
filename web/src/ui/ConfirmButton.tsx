import { useState, type ReactNode } from "react";
import { Button } from "./Button";

interface ConfirmButtonProps {
  readonly children: ReactNode;
  readonly confirmLabel: string;
  readonly disabled?: boolean;
  readonly onConfirm: () => void;
}

export function ConfirmButton({ children, confirmLabel, disabled, onConfirm }: ConfirmButtonProps) {
  const [confirming, setConfirming] = useState(false);

  if (!confirming) {
    return (
      <Button variant="danger" disabled={disabled} onClick={() => { setConfirming(true); }}>
        {children}
      </Button>
    );
  }

  return (
    <span className="inline-flex gap-2">
      <Button onClick={() => { setConfirming(false); }}>Cancel</Button>
      <Button
        variant="danger"
        disabled={disabled}
        onClick={() => {
          setConfirming(false);
          onConfirm();
        }}
      >
        {confirmLabel}
      </Button>
    </span>
  );
}
