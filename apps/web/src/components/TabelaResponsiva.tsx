import type { ReactNode } from 'react';
import { Card, Empty, Grid, Pagination, Table } from 'antd';
import type { ColumnsType } from 'antd/es/table';

export interface PaginacaoTabela {
  current: number;
  pageSize: number;
  total: number;
  onChange: (pagina: number) => void;
  showTotal?: (total: number) => string;
}

interface Props<T extends object> {
  colunas: ColumnsType<T>;
  dados: T[];
  rowKey: keyof T | ((registro: T) => string);
  carregando?: boolean;
  paginacao?: PaginacaoTabela;
  onRowClick?: (registro: T) => void;
  /** Título do cartão no celular (padrão: primeira coluna). */
  tituloCartao?: (registro: T) => ReactNode;
  /** Quantos campos exibir antes de "Ver mais detalhes". */
  camposVisiveis?: number;
  vazio?: ReactNode;
}

function chaveDe<T extends object>(rowKey: keyof T | ((r: T) => string), registro: T): string {
  return typeof rowKey === 'function' ? rowKey(registro) : String(registro[rowKey]);
}

function valorDaColuna<T extends object>(coluna: any, registro: T, indice: number): ReactNode {
  const valor = coluna.dataIndex ? (registro as Record<string, unknown>)[String(coluna.dataIndex)] : undefined;
  if (coluna.render) return coluna.render(valor, registro, indice);
  if (valor === null || valor === undefined || valor === '') return '—';
  return String(valor);
}

/**
 * Tabela com dois modos: tabela no desktop e cartões empilhados no celular
 * (RF-MOB-PAINEL-02). No celular mostra os campos principais e esconde o
 * restante em "Ver mais detalhes", sem rolagem horizontal.
 */
export default function TabelaResponsiva<T extends object>({
  colunas,
  dados,
  rowKey,
  carregando,
  paginacao,
  onRowClick,
  tituloCartao,
  camposVisiveis = 4,
  vazio,
}: Props<T>) {
  const telas = Grid.useBreakpoint();
  const celular = !telas.lg;

  if (!celular) {
    return (
      <Table
        rowKey={rowKey as never}
        loading={carregando}
        dataSource={dados}
        scroll={{ x: 'max-content' }}
        pagination={
          paginacao
            ? {
                current: paginacao.current,
                pageSize: paginacao.pageSize,
                total: paginacao.total,
                onChange: paginacao.onChange,
                showTotal: paginacao.showTotal,
              }
            : false
        }
        onRow={
          onRowClick
            ? (registro) => ({ onClick: () => onRowClick(registro), style: { cursor: 'pointer' } })
            : undefined
        }
        columns={colunas}
      />
    );
  }

  const colunaAcoes = colunas.find((c) => c.title === 'Ações' || c.key === 'acoes');
  const colunasDados = colunas.filter((c) => c !== colunaAcoes);
  const [principal, ...restantes] = colunasDados;
  const visiveis = restantes.slice(0, camposVisiveis);
  const ocultas = restantes.slice(camposVisiveis);

  return (
    <div className="tabela-cartoes">
      {dados.length === 0 ? (
        <Empty description={vazio ?? 'Nenhum registro encontrado.'} />
      ) : (
        dados.map((registro, indice) => (
          <Card
            key={chaveDe(rowKey, registro)}
            size="small"
            className="cartao-item"
            hoverable={!!onRowClick}
            onClick={onRowClick ? () => onRowClick(registro) : undefined}
          >
            <div className="cartao-titulo">
              {tituloCartao ? tituloCartao(registro) : valorDaColuna(principal, registro, indice)}
            </div>

            <div className="cartao-campos">
              {visiveis.map((coluna, i) => {
                const rotulo = typeof coluna.title === 'string' ? coluna.title : '';
                return (
                  <div className="cartao-campo" key={`${rotulo}-${i}`}>
                    {rotulo && <span className="cartao-rotulo">{rotulo}</span>}
                    <span className="cartao-valor">{valorDaColuna(coluna, registro, indice)}</span>
                  </div>
                );
              })}
            </div>

            {ocultas.length > 0 && (
              <details className="cartao-mais">
                <summary>Ver mais detalhes</summary>
                <div className="cartao-campos">
                  {ocultas.map((coluna, i) => {
                    const rotulo = typeof coluna.title === 'string' ? coluna.title : '';
                    return (
                      <div className="cartao-campo" key={`${rotulo}-extra-${i}`}>
                        {rotulo && <span className="cartao-rotulo">{rotulo}</span>}
                        <span className="cartao-valor">{valorDaColuna(coluna, registro, indice)}</span>
                      </div>
                    );
                  })}
                </div>
              </details>
            )}

            {colunaAcoes && (
              <div className="cartao-acoes" onClick={(e) => e.stopPropagation()}>
                {valorDaColuna(colunaAcoes, registro, indice)}
              </div>
            )}
          </Card>
        ))
      )}

      {paginacao && paginacao.total > paginacao.pageSize && (
        <div className="cartoes-paginacao">
          <Pagination
            simple
            current={paginacao.current}
            pageSize={paginacao.pageSize}
            total={paginacao.total}
            onChange={paginacao.onChange}
          />
        </div>
      )}
    </div>
  );
}
