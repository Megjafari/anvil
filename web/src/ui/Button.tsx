import type { ButtonHTMLAttributes } from "react";

type ButtonVariant = "primary" | "secondary" | "danger" | "quiet" | "quiet-danger";
type ButtonSize = "regular" | "compact";

const variantClasses: Record<ButtonVariant, string> = {
  primary: "bg-accent text-accent-ink hover:brightness-110",
  secondary: "border border-line bg-raised text-ink hover:border-muted",
  danger: "border border-danger/40 bg-danger/10 text-danger hover:bg-danger/20",
  quiet: "text-muted hover:bg-raised hover:text-ink",
  "quiet-danger": "text-danger/80 hover:bg-danger/10 hover:text-danger",
};

const sizeClasses: Record<ButtonSize, string> = {
  regular: "min-h-11 px-4 text-sm",
  compact: "min-h-10 px-3 text-sm",
};

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  readonly variant?: ButtonVariant;
  readonly size?: ButtonSize;
}

export function Button({ variant = "secondary", size = "regular", className = "", type = "button", ...props }: ButtonProps) {
  return (
    <button
      type={type}
      className={`inline-flex items-center justify-center gap-2 rounded-lg font-medium transition active:scale-[0.97] disabled:pointer-events-none disabled:opacity-50 ${sizeClasses[size]} ${variantClasses[variant]} ${className}`}
      {...props}
    />
  );
}
