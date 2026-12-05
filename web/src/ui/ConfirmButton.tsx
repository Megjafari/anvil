import { useState, type ReactNode } from "react";
import { Button } from "./Button";

interface ConfirmButtonProps {
  readonly children: ReactNode;
  readonly confirmLabel: string;
  readonly disabled?: boolean;
  readonly onConfirm: () => void;
  readonly quiet?: boolean;
}

export function ConfirmButton({ children, confirmLabel, disabled, onConfirm, quiet = false }: ConfirmButtonProps) {
  const [confirming, setConfirming] = useState(false);
  const size = quiet ? "compact" : "regular";

  if (!confirming) {
    return (
      <Button
        variant={quiet ? "quiet-danger" : "danger"}
        size={size}
        disabled={disabled}
        onClick={() => { setConfirming(true); }}
      >
        {children}
      </Button>
    );
  }

  return (
    <span className="inline-flex gap-2">
      <Button variant={quiet ? "quiet" : "secondary"} size={size} onClick={() => { setConfirming(false); }}>
        Cancel
      </Button>
      <Button
        variant="danger"
        size={size}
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
