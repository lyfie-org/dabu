export function ErrorText({ children }: { children: string | undefined }) {
  return children ? (
    <p className="error" role="alert">
      {children}
    </p>
  ) : null;
}
