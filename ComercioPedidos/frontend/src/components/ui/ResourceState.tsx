export default function ResourceState({
  loading,
  error,
  empty,
  onRetry,
  onCreate,
}: {
  loading?: boolean;
  error?: string;
  empty?: string;
  onRetry?: () => void;
  onCreate?: () => void;
}) {
  if (loading)
    return (
      <div role="status" className="resource-state">
        <span className="spinner" aria-hidden="true" />
        Cargando datos…
        <div className="skeleton-stack" aria-hidden="true">
          <i />
          <i />
          <i />
        </div>
      </div>
    );
  if (error)
    return (
      <div role="alert" className="error-message resource-state">
        <p>{error}</p>
        {onRetry && (
          <button className="btn btn-secondary" onClick={onRetry}>
            Reintentar
          </button>
        )}
      </div>
    );
  return (
    <div className="resource-state">
      <svg
        className="empty-illustration"
        aria-hidden="true"
        width="64"
        height="64"
        viewBox="0 0 64 64"
        fill="none"
      >
        <rect
          x="12"
          y="10"
          width="40"
          height="44"
          rx="10"
          stroke="currentColor"
          strokeWidth="2"
        />
        <path
          d="M23 24h18M23 32h12M23 40h8"
          stroke="currentColor"
          strokeWidth="2"
          strokeLinecap="round"
        />
      </svg>
      <h3>{empty || "No hay resultados"}</h3>
      <p>Probá con otros filtros o registrá la primera operación.</p>
      {onCreate && (
        <button className="btn btn-primary" onClick={onCreate}>
          Crear pedido
        </button>
      )}
    </div>
  );
}
