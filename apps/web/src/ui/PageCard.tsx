import type { ReactNode } from 'react';
import { Box, Card, CardContent } from '@mui/material';
import { Typography } from './layout';

interface Props {
  titulo?: ReactNode;
  extra?: ReactNode;
  children: ReactNode;
  semPadding?: boolean;
  sx?: object;
}

export default function PageCard({ titulo, extra, children, semPadding, sx }: Props) {
  return (
    <Card sx={sx}>
      {(titulo || extra) && (
        <Box
          sx={{
            px: 2,
            py: 1.75,
            display: 'flex',
            flexDirection: { xs: 'column', sm: 'row' },
            alignItems: { xs: 'stretch', sm: 'center' },
            justifyContent: 'space-between',
            gap: 1,
            flexWrap: 'wrap',
            borderBottom: '1px solid',
            borderColor: 'divider',
          }}
        >
          {titulo && (
            <Typography component="div" variant="h6" sx={{ fontSize: 16, fontWeight: 700, minWidth: 0 }}>
              {titulo}
            </Typography>
          )}
          {extra && <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 1, width: { xs: '100%', sm: 'auto' } }}>{extra}</Box>}
        </Box>
      )}
      <CardContent sx={semPadding ? { p: 0, '&:last-child': { pb: 0 } } : undefined}>{children}</CardContent>
    </Card>
  );
}
