interface ErrorMessageProps {
  readonly error: Error | null;
}

export function ErrorMessage({ error }: ErrorMessageProps) {
  if (!error) {
    return null;
  }

  return (
    <p role="alert" className="text-sm text-danger">
      {error.message}
    </p>
  );
}
