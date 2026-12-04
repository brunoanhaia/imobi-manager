import { createTheme } from '@mui/material/styles';

export const theme = createTheme({
  palette: {
    mode: 'light',
    primary: { main: '#1d4ed8', contrastText: '#fff' },
    secondary: { main: '#0f172a' },
    background: { default: '#f5f5f5', paper: '#ffffff' },
    text: { primary: '#1f2937', secondary: '#6b7280' },
    divider: '#e2e5ea',
  },
  shape: { borderRadius: 10 },
  typography: {
    fontFamily: "system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif",
    button: { textTransform: 'none', fontWeight: 600 },
    h6: { fontWeight: 700 },
  },
  components: {
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: { root: { minHeight: 40, borderRadius: 8 } },
    },
    MuiTextField: { defaultProps: { size: 'small', fullWidth: true } },
    MuiFormControl: { defaultProps: { size: 'small', fullWidth: true } },
    MuiSelect: { defaultProps: { size: 'small' } },
    MuiAutocomplete: { defaultProps: { size: 'small' } },
    MuiCard: {
      styleOverrides: {
        root: { border: '1px solid #e2e5ea', boxShadow: 'none', borderRadius: 10 },
      },
    },
    MuiCardHeader: {
      styleOverrides: {
        root: { padding: '14px 18px' },
        title: { fontSize: 16, fontWeight: 700 },
        action: { marginRight: 0 },
      },
    },
    MuiCardContent: {
      styleOverrides: { root: { padding: 18, '&:last-child': { paddingBottom: 18 } } },
    },
    MuiTableCell: {
      styleOverrides: { root: { fontSize: 13, padding: '10px 12px' } },
    },
    MuiChip: { defaultProps: { size: 'small' } },
    MuiDialog: {
      styleOverrides: { paper: { borderRadius: 12, margin: 12, width: '100%' } },
    },
    MuiToolbar: { styleOverrides: { root: { minHeight: 60 } } },
    MuiInputBase: { styleOverrides: { root: { fontSize: 14 } } },
    MuiFormLabel: { styleOverrides: { root: { fontSize: 14 } } },
  },
});
