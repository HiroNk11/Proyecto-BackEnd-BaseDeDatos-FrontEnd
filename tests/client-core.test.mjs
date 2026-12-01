import test from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import ts from "../ComercioPedidos/frontend/node_modules/typescript/lib/typescript.js";

async function load(client, file) {
  const source = await readFile(
    new URL(`../${client}/src/lib/${file}.ts`, import.meta.url),
    "utf8",
  );
  const { outputText } = ts.transpileModule(source, {
    compilerOptions: {
      module: ts.ModuleKind.ESNext,
      target: ts.ScriptTarget.ES2022,
    },
  });
  return import(
    `data:text/javascript;base64,${Buffer.from(outputText + `\n// ${client}/${file}`).toString("base64")}`
  );
}
for (const client of ["ComercioPedidos/frontend", "comercio-pedidos-mobile"]) {
  const problem = await load(client, "problem");
  const session = await load(client, "session");
  const lifecycle = await load(client, "lifecycle");
  test(`${client}: lifecycle exposes preparation and shipping without skipping stages`, () => {
    assert.deepEqual(lifecycle.orderActions("Confirmado"), [
      "preparar",
      "cancelar",
    ]);
    assert.deepEqual(lifecycle.orderActions("EnPreparacion"), [
      "enviar",
      "cancelar",
    ]);
    assert.deepEqual(lifecycle.orderActions("Enviado"), [
      "entregar",
      "cancelar",
    ]);
    assert.deepEqual(lifecycle.orderActions("Entregado"), []);
    assert.deepEqual(lifecycle.orderActions("Cancelado"), []);
    assert.deepEqual(lifecycle.orderActions("unknown"), []);
    assert.equal(lifecycle.stateLabel("EnPreparacion"), "En preparación");
  });
  test(`${client}: availability uses configurable inclusive minimum instead of fixed five`, () => {
    assert.equal(lifecycle.availability(0, 3), "Sin stock");
    assert.equal(lifecycle.availability(3, 3), "Últimas unidades");
    assert.equal(lifecycle.availability(4, 3), "Disponible");
    assert.equal(lifecycle.availability(9, 10), "Últimas unidades");
  });
  test(`${client}: ProblemDetails preserves validation fields and uses actual HTTP status`, () => {
    const error = problem.parseProblem(400, {
      status: 200,
      title: "Validation",
      errors: {
        "$.Detalles[0].Cantidad": ["Debe ser positiva.", 99],
        Email: ["Email inválido."],
      },
    });
    assert.equal(error.status, 400);
    assert.match(error.message, /Cantidad: Debe ser positiva/);
    assert.match(error.message, /Email: Email inválido/);
    assert.deepEqual(error.fields.Email, ["Email inválido."]);
  });
  test(`${client}: 401/403 clear messages without leaking internal error or token`, () => {
    for (const status of [401, 403, 500]) {
      const error = problem.parseProblem(status, { detail: "private-marker" });
      assert.ok(!error.message.includes("private-marker"));
      assert.equal(error.status, status);
    }
  });
  test(`${client}: malformed / legacy / plain error bodies remain usable`, () => {
    assert.match(problem.parseProblem(409, null).message, /stock/);
    assert.equal(
      problem.parseProblem(422, { mensaje: "Producto inactivo." }).message,
      "Producto inactivo.",
    );
    assert.equal(
      problem.parseProblem(400, { errors: { Precio: "invalid format" } }).fields
        .Precio,
      undefined,
    );
    assert.ok(
      problem
        .errorMessage(new TypeError("Failed to fetch"))
        .includes("conectar"),
    );
  });
  test(`${client}: token provider, revision, stale errors and forbidden notice`, async () => {
    let calls = 0;
    const unsubscribe = session.subscribeSession(() => calls++);
    session.setAccessTokenProvider(async () => "header.payload.signature");
    const revision = session.getSessionSnapshot().revision;
    assert.equal(await session.getAccessToken(), "header.payload.signature");
    session.reportSession(401, revision - 1);
    assert.equal(session.getSessionSnapshot().status, null);
    session.reportSession(403, revision);
    assert.equal(session.getSessionSnapshot().status, 403);
    session.dismissSessionNotice();
    assert.equal(session.getSessionSnapshot().status, null);
    session.reportSession(401, revision);
    session.reportSession(403, revision);
    assert.equal(session.getSessionSnapshot().status, 401);
    assert.equal(session.setDevelopmentToken("not a token"), false);
    assert.equal(session.setDevelopmentToken("new.payload.signature"), true);
    assert.equal(session.getSessionSnapshot().status, null);
    session.clearSession();
    assert.equal(await session.getAccessToken(), null);
    assert.ok(calls >= 4);
    unsubscribe();
  });
}

for (const client of ["ComercioPedidos/frontend", "comercio-pedidos-mobile"]) {
  const core = await load(client, "orderDraft");
  const item = {productoId: 1, nombreProducto: "Remera L", cantidad: 2, stockDisponible: 3, precioUnitario: 100, candidatos: [], warnings: [], estado: "ok"};
  test(`${client}: draft excludes unresolved and excessive quantities from checkout`, () => {
    assert.equal(core.draftReview([item]).valid, true);
    assert.equal(core.draftReview([{...item, cantidad: 4}]).valid, false);
    assert.equal(core.draftReview([{...item, productoId: null}]).valid, false);
    assert.throws(() => core.toCheckout(1, [{...item, cantidad: 4}]));
    assert.equal(core.draftReview([item, item]).valid, false);
    assert.equal(core.draftReview([{...item, cantidad: 1.5}]).valid, false);
  });
  test(`${client}: explicit variant and quantity edits produce reviewable checkout`, () => {
    const selected = core.selectCandidate({...item, productoId: null}, {productoId: 2, nombreProducto: "Remera M", precioUnitario: 120, stockDisponible: 8});
    assert.equal(core.draftReview([selected]).total, 240);
    assert.deepEqual(core.toCheckout(3, [selected]), {clienteId: 3, detalles: [{productoId: 2, cantidad: 2}]});
  });
  test(`${client}: identical retry reuses idempotency key; edits and successful completion rotate it`, () => {
    let generated = 0;
    const attempt = core.createOrderAttempt(() => `key-${++generated}`);
    const order = {clienteId: 1, detalles: [{productoId: 1, cantidad: 1}, {productoId: 2, cantidad: 2}]};
    assert.equal(attempt.keyFor(order), "key-1");
    assert.equal(attempt.keyFor({...order, detalles: [...order.detalles].reverse()}), "key-1");
    assert.equal(attempt.keyFor({...order, clienteId: 2}), "key-2");
    attempt.complete();
    assert.equal(attempt.keyFor({...order, clienteId: 2}), "key-3");
  });
}

const reports = await load("ComercioPedidos/frontend", "reports");
test("reports: UTC quick ranges include both edges across month/year/leap boundaries", () => {
  assert.deepEqual(reports.reportRange(7, new Date("2026-01-03T01:00:00Z")), {desde:"2025-12-28",hasta:"2026-01-03"});
  assert.deepEqual(reports.reportRange(1, new Date("2026-11-30T23:00:00Z")), {desde:"2026-11-30",hasta:"2026-11-30"});
  assert.deepEqual(reports.reportRange(7, new Date("2024-03-01T12:00:00Z")), {desde:"2024-02-24",hasta:"2024-03-01"});
});
test("reports: date errors stop invalid downloads and query preserves optional filters", () => {
  assert.match(reports.reportFilterError({desde:"2026-11-30",hasta:"2026-11-29"}), /posterior/);
  assert.match(reports.reportFilterError({desde:"2026-02-30",hasta:"2026-03-01"}), /válidas/);
  assert.match(reports.reportFilterError({desde:"2020-01-01",hasta:"2026-11-29"}), /366/);
  assert.equal(reports.reportFilterError({desde:"2026-11-01",hasta:"2026-11-30"}), "");
  assert.equal(reports.reportParams({desde:"2026-11-01",hasta:"2026-11-30",estado:"Confirmado",productoId:2}).toString(), "desde=2026-11-01&hasta=2026-11-30&estado=Confirmado&productoId=2");
});
test("reports: download filenames cannot introduce paths and bars handle empty data", () => {
  assert.equal(reports.reportFilename('attachment; filename="pedidos-20261101.csv"',"fallback.csv"),"pedidos-20261101.csv");
  assert.equal(reports.reportFilename('attachment; filename="../../token.csv"',"fallback.csv"),"fallback.csv");
  assert.equal(reports.reportFilename(undefined,"fallback.csv"),"fallback.csv");
  assert.equal(reports.reportBar(0,0),0);assert.equal(reports.reportBar(200,100),100);assert.equal(reports.reportBar(25,100),25);
});

for (const client of ["ComercioPedidos/frontend","comercio-pedidos-mobile"]) {
 const payments = await load(client,"payments");
 test(`${client}: payment state badges and trusted Checkout Pro origins`, () => {
  assert.equal(payments.paymentTone("Aprobado"),"success");assert.equal(payments.paymentTone("Rechazado"),"danger");assert.equal(payments.paymentTone("Pendiente"),"pending");
  assert.equal(payments.validCheckoutUrl("https://www.mercadopago.com.ar/checkout/v1/redirect?pref_id=42"),true);
  for(const url of ["javascript:alert(1)","https://mercadopago.com.ar.evil.example/checkout","https://user:password@www.mercadopago.com.ar/checkout","http://www.mercadopago.com.ar/checkout","/pedidos?checkout=simulado"]) assert.equal(payments.validCheckoutUrl(url),false);
 });
 test(`${client}: PDF downloads reject error/HTML bodies before saving`, () => {
  payments.validatePdf(new TextEncoder().encode("%PDF-1.4\nfixture"));assert.throws(()=>payments.validatePdf(new TextEncoder().encode("<html>Error</html>")),/PDF válido/);assert.throws(()=>payments.validatePdf(new Uint8Array()));
 });
}
