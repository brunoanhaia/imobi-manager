import { cloneElement, useState } from 'react';
import type { MouseEvent, ReactElement } from 'react';
import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle } from '@mui/material';

interface Props {
  titulo: string;
  descricao?: string;
  confirmarTexto?: string;
  onConfirm: () => void;
  children: ReactElement<{ onClick?: (e: MouseEvent) => void }>;
}

/** Substitui o Popconfirm do antd: abre um Dialog de confirmação. */
export default function Confirmar({ titulo, descricao, confirmarTexto = 'Confirmar', onConfirm, children }: Props) {
  const [aberto, setAberto] = useState(false);

  return (
    <>
      {cloneElement(children, {
        onClick: (e: MouseEvent) => {
          e.stopPropagation();
          children.props.onClick?.(e);
          setAberto(true);
        },
      })}
      <Dialog open={aberto} onClose={() => setAberto(false)} maxWidth="xs">
        <DialogTitle>{titulo}</DialogTitle>
        {descricao && (
          <DialogContent>
            <DialogContentText>{descricao}</DialogContentText>
          </DialogContent>
        )}
        <DialogActions>
          <Button onClick={() => setAberto(false)}>Cancelar</Button>
          <Button
            color="error"
            variant="contained"
            onClick={() => {
              setAberto(false);
              onConfirm();
            }}
          >
            {confirmarTexto}
          </Button>
        </DialogActions>
      </Dialog>
    </>
  );
}
