const steps = [
  "Pendiente",
  "Confirmado",
  "EnPreparacion",
  "Enviado",
  "Entregado",
];
export default function OrderStepper({ estado }: { estado: string }) {
  const current = steps.indexOf(estado);
  if (estado === "Cancelado")
    return (
      <div
        className="cancelled-note"
        aria-hidden="true"
        data-label="Pedido cancelado · flujo finalizado"
      />
    );
  return (
    <div className="order-stepper" aria-hidden="true">
      {steps.map((step, index) => (
        <span
          className={index <= current ? "step reached" : "step"}
          data-label={step === "EnPreparacion" ? "En preparación" : step}
          key={step}
        >
          <i data-number={index + 1} />
        </span>
      ))}
    </div>
  );
}
