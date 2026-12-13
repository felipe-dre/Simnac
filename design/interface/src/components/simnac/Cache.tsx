import { useMemo, useState } from "react";
import { Search, Download } from "lucide-react";
import { Badge, Btn, Card, PageHeader } from "./ui";
import { cn } from "@/lib/utils";

type Row = { cnpj: string; nome: string; simples: "Optante" | "Não Optante" | "MEI"; ibs: "Regime Regular" | "Padrão Simples" | "Regime Normal"; origem: "Portal Receita" | "DuckDB Offline"; data: string; idade: number };
const rows: Row[] = [
  { cnpj: "00.123.456/0001-99", nome: "ALPHA INDUSTRIA E COMERCIO LTDA", simples: "Optante", ibs: "Regime Regular", origem: "Portal Receita", data: "13/12/2026 09:21", idade: 0 },
  { cnpj: "07.452.118/0001-30", nome: "BETA SERVICOS DE LOGISTICA LTDA", simples: "Optante", ibs: "Padrão Simples", origem: "Portal Receita", data: "13/12/2026 09:18", idade: 0 },
  { cnpj: "11.908.334/0001-05", nome: "COMERCIAL GAMA DISTRIBUIDORA EIRELI", simples: "Optante", ibs: "Regime Regular", origem: "Portal Receita", data: "05/12/2026 14:02", idade: 8 },
  { cnpj: "33.000.167/0001-01", nome: "PETROLEO BRASILEIRO S A PETROBRAS", simples: "Não Optante", ibs: "Regime Normal", origem: "DuckDB Offline", data: "01/12/2026 03:10", idade: 12 },
  { cnpj: "12.ABC.345/0001-10", nome: "NOVA ERA SOLUCOES DIGITAIS LTDA", simples: "Optante", ibs: "Regime Regular", origem: "Portal Receita", data: "21/11/2026 10:45", idade: 22 },
  { cnpj: "45.812.903/0001-62", nome: "MARIA APARECIDA SOUZA 32145678901", simples: "MEI", ibs: "Padrão Simples", origem: "DuckDB Offline", data: "01/12/2026 03:10", idade: 12 },
  { cnpj: "23.611.470/0001-88", nome: "DELTA TECNOLOGIA E SISTEMAS LTDA", simples: "Optante", ibs: "Padrão Simples", origem: "Portal Receita", data: "02/11/2026 16:33", idade: 41 },
  { cnpj: "60.746.948/0001-12", nome: "BANCO BRADESCO S A", simples: "Não Optante", ibs: "Regime Normal", origem: "DuckDB Offline", data: "01/12/2026 03:10", idade: 12 },
  { cnpj: "04.209.551/0001-47", nome: "PADARIA E CONFEITARIA SAO JORGE LTDA", simples: "Optante", ibs: "Padrão Simples", origem: "Portal Receita", data: "28/11/2026 11:20", idade: 15 },
  { cnpj: "38.117.264/0001-90", nome: "JOAO PEDRO LIMA REFORMAS 21987654300", simples: "MEI", ibs: "Padrão Simples", origem: "DuckDB Offline", data: "01/12/2026 03:10", idade: 12 },
  { cnpj: "09.336.781/0001-23", nome: "OMEGA ENGENHARIA E CONSTRUCOES LTDA", simples: "Optante", ibs: "Regime Regular", origem: "Portal Receita", data: "25/10/2026 08:57", idade: 49 },
  { cnpj: "02.558.157/0001-62", nome: "TELEFONICA BRASIL S.A.", simples: "Não Optante", ibs: "Regime Normal", origem: "DuckDB Offline", data: "01/12/2026 03:10", idade: 12 },
];
const chips = ["Todos", "Simples + IBS/CBS Regular", "Simples Padrão", "Não Optante", "MEI", "Vencidos > 30d"] as const;
type Chip = (typeof chips)[number];
const digits = (s: string) => s.replace(/[^0-9A-Z]/gi, "").toUpperCase();

export function Cache() {
  const [q, setQ] = useState("");
  const [chip, setChip] = useState<Chip>("Todos");
  const list = useMemo(() => rows.filter((r) => {
    const okChip = chip === "Todos" ? true
      : chip === "Simples + IBS/CBS Regular" ? r.simples === "Optante" && r.ibs === "Regime Regular"
      : chip === "Simples Padrão" ? r.simples === "Optante" && r.ibs === "Padrão Simples"
      : chip === "Não Optante" ? r.simples === "Não Optante"
      : chip === "MEI" ? r.simples === "MEI" : r.idade > 30;
    const t = q.trim();
    const okQ = !t || r.nome.toLowerCase().includes(t.toLowerCase()) || (digits(t).length > 0 && digits(r.cnpj).includes(digits(t)));
    return okChip && okQ;
  }), [q, chip]);

  return (
    <div>
      <PageHeader title="Base e Cache Local (SQLite)" subtitle={<><span className="mono font-semibold text-foreground">14.820</span> empresas armazenadas • validade padrão de 30 dias</>} />
      <Card className="flex items-center gap-3 p-3">
        <div className="flex h-8 w-80 shrink-0 items-center gap-2 rounded-md border border-input border-b-2 border-b-primary bg-card px-2">
          <Search size={14} className="text-muted-foreground" />
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="CNPJ completo, CNPJ básico ou Razão Social" className="w-full bg-transparent text-[13px] outline-hidden" />
        </div>
        <div className="flex flex-wrap gap-1.5">
          {chips.map((c) => <button key={c} type="button" onClick={() => setChip(c)} className={cn("rounded-full border px-3 py-1 text-[12px]", chip === c ? "border-primary bg-primary text-primary-foreground" : "border-border hover:bg-accent")}>{c}</button>)}
        </div>
        <Btn className="ml-auto"><Download size={14} />Exportar Filtrados</Btn>
      </Card>
      <Card className="mt-3 overflow-hidden">
        <table className="w-full text-[13px]">
          <thead className="bg-secondary text-left text-[12px] text-muted-foreground">
            <tr>{["CNPJ Completo", "Razão Social", "Simples Nacional", "Regime IBS/CBS", "Origem", "Última Verificação", "Validade"].map((h) => <th key={h} className="px-4 py-2 font-medium">{h}</th>)}</tr>
          </thead>
          <tbody>
            {list.map((r) => (
              <tr key={r.cnpj} className="border-t border-border hover:bg-secondary">
                <td className="mono whitespace-nowrap px-4 py-2 font-semibold">{r.cnpj}</td>
                <td className="max-w-[280px] truncate px-4 py-2">{r.nome}</td>
                <td className="px-4 py-2"><Badge tone={r.simples === "Optante" ? "success" : r.simples === "MEI" ? "warning" : "neutral"}>{r.simples}</Badge></td>
                <td className="px-4 py-2"><Badge tone={r.ibs === "Regime Regular" ? "info" : "neutral"}>{r.ibs}</Badge></td>
                <td className="px-4 py-2 text-muted-foreground">{r.origem}</td>
                <td className="mono whitespace-nowrap px-4 py-2 text-muted-foreground">{r.data}</td>
                <td className="px-4 py-2">{r.idade > 30 ? <Badge tone="danger">Expirado</Badge> : <span className="mono text-[12px] text-success">Válido ({30 - r.idade}d)</span>}</td>
              </tr>
            ))}
            {list.length === 0 && <tr><td colSpan={7} className="px-4 py-8 text-center text-muted-foreground">Nenhuma empresa encontrada com esses filtros.</td></tr>}
          </tbody>
        </table>
        <div className="border-t border-border px-4 py-2 text-[12px] text-muted-foreground">Exibindo <span className="mono">{list.length}</span> de <span className="mono">14.820</span> registros</div>
      </Card>
    </div>
  );
}
