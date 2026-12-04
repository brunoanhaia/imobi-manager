import { Stack as MuiStack, Typography as MuiTypography } from '@mui/material';
import type { StackProps, SxProps, Theme, TypographyProps } from '@mui/material';
import type { ReactNode } from 'react';

type StackExtra = {
  alignItems?: string | Record<string, string>;
  justifyContent?: string | Record<string, string>;
  flexWrap?: string | Record<string, string>;
};

type TypographyExtra = {
  fontWeight?: number | string | Record<string, number | string>;
  display?: string | Record<string, string>;
};

/** MUI 9 removeu atalhos de sistema do Stack; mantemos a API ergonômica via sx. */
export function Stack({
  alignItems, justifyContent, flexWrap, sx, ...rest
}: StackProps & StackExtra & { sx?: SxProps<Theme>; children?: ReactNode }) {
  return (
    <MuiStack
      {...rest}
      sx={{
        alignItems,
        justifyContent,
        flexWrap,
        ...(sx as object),
      }}
    />
  );
}

/** Idem para Typography: fontWeight/display viram sx. */
export function Typography({
  fontWeight, display, sx, ...rest
}: TypographyProps & TypographyExtra & { sx?: SxProps<Theme>; children?: ReactNode }) {
  return (
    <MuiTypography
      {...rest}
      sx={{
        fontWeight,
        display,
        ...(sx as object),
      }}
    />
  );
}
