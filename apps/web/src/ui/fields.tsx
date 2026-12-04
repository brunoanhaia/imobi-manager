import type { ReactNode } from 'react';
import { Controller } from 'react-hook-form';
import type { Control, FieldValues, Path, RegisterOptions } from 'react-hook-form';
import {
  Autocomplete, Checkbox, FormControl, FormControlLabel, FormHelperText, FormLabel,
  InputAdornment, MenuItem, Radio, RadioGroup, TextField,
} from '@mui/material';
import { DatePicker } from '@mui/x-date-pickers/DatePicker';
import type { Dayjs } from 'dayjs';

type Base<T extends FieldValues> = {
  control: Control<T>;
  name: Path<T>;
  label: string;
  rules?: RegisterOptions<T>;
  disabled?: boolean;
  required?: boolean;
};

export function CampoTexto<T extends FieldValues>({
  control, name, label, rules, disabled, required, type = 'text', multiline, rows,
  placeholder, autoComplete, inputMode, helperText,
}: Base<T> & {
  type?: string; multiline?: boolean; rows?: number; placeholder?: string;
  autoComplete?: string; inputMode?: 'text' | 'numeric' | 'decimal' | 'tel' | 'email' | 'search';
  helperText?: string;
}) {
  return (
    <Controller
      control={control}
      name={name}
      rules={rules}
      render={({ field, fieldState }) => (
        <TextField
          {...field}
          value={field.value ?? ''}
          label={label}
          type={type}
          multiline={multiline}
          rows={rows}
          placeholder={placeholder}
          autoComplete={autoComplete}
          disabled={disabled}
          required={required}
          error={!!fieldState.error}
          helperText={fieldState.error?.message ?? helperText}
          slotProps={{ htmlInput: { inputMode } }}
        />
      )}
    />
  );
}

export function CampoNumero<T extends FieldValues>({
  control, name, label, rules, disabled, required, min, max, step = '0.01', prefix, suffix, helperText,
}: Base<T> & { min?: number; max?: number; step?: number | string; prefix?: string; suffix?: string; helperText?: string }) {
  return (
    <Controller
      control={control}
      name={name}
      rules={rules}
      render={({ field, fieldState }) => (
        <TextField
          {...field}
          value={field.value ?? ''}
          label={label}
          type="number"
          disabled={disabled}
          required={required}
          error={!!fieldState.error}
          helperText={fieldState.error?.message ?? helperText}
          slotProps={{
            htmlInput: { inputMode: 'decimal', min, max, step },
            input: {
              startAdornment: prefix ? <InputAdornment position="start">{prefix}</InputAdornment> : undefined,
              endAdornment: suffix ? <InputAdornment position="end">{suffix}</InputAdornment> : undefined,
            },
          }}
          onChange={(e) => field.onChange(e.target.value === '' ? null : Number(e.target.value))}
        />
      )}
    />
  );
}

export function CampoSelect<T extends FieldValues>({
  control, name, label, rules, disabled, required, options, multiple, placeholder,
}: Base<T> & {
  options: { value: string | number; label: string }[];
  multiple?: boolean;
  placeholder?: string;
}) {
  return (
    <Controller
      control={control}
      name={name}
      rules={rules}
      render={({ field, fieldState }) => (
        <TextField
          {...field}
          value={field.value ?? (multiple ? [] : '')}
          select
          label={label}
          disabled={disabled}
          required={required}
          error={!!fieldState.error}
          helperText={fieldState.error?.message}
          slotProps={{
            select: {
              multiple,
              displayEmpty: !!placeholder,
              renderValue: multiple
                ? (selected: unknown) => {
                    const valores = selected as (string | number)[];
                    if (!valores?.length) return placeholder ?? '';
                    return valores
                      .map((v) => options.find((o) => o.value === v)?.label ?? v)
                      .join(', ');
                  }
                : undefined,
            },
          }}
        >
          {placeholder && !multiple && (
            <MenuItem value="" disabled>{placeholder}</MenuItem>
          )}
          {options.map((o) => (
            <MenuItem key={o.value} value={o.value}>
              {multiple ? <Checkbox size="small" checked={(field.value as (string | number)[] ?? []).includes(o.value)} /> : null}
              {o.label}
            </MenuItem>
          ))}
        </TextField>
      )}
    />
  );
}

export function CampoAutocomplete<T extends FieldValues>({
  control, name, label, rules, disabled, required, options, multiple, placeholder, helperText,
}: Base<T> & {
  options: { value: string | number; label: string }[];
  multiple?: boolean;
  placeholder?: string;
  helperText?: string;
}) {
  return (
    <Controller
      control={control}
      name={name}
      rules={rules}
      render={({ field, fieldState }) => {
        const selecionados = multiple
          ? options.filter((o) => (field.value as (string | number)[] ?? []).includes(o.value))
          : options.find((o) => o.value === field.value) ?? null;
        return (
          <Autocomplete
            options={options}
            value={selecionados}
            multiple={multiple}
            disabled={disabled}
            onChange={(_, valor) => {
              if (multiple) {
                field.onChange(Array.isArray(valor) ? valor.map((v) => v.value) : []);
              } else {
                field.onChange(valor ? (valor as { value: string | number }).value : null);
              }
            }}
            getOptionLabel={(o) => ('label' in o ? o.label : '')}
            isOptionEqualToValue={(a, b) => ('value' in a ? a.value : a) === ('value' in b ? b.value : b)}
            renderInput={(params) => (
              <TextField
                {...params}
                label={label}
                placeholder={placeholder}
                required={required}
                error={!!fieldState.error}
                helperText={fieldState.error?.message ?? helperText}
              />
            )}
          />
        );
      }}
    />
  );
}

export function CampoData<T extends FieldValues>({
  control, name, label, rules, disabled, required, minDate, maxDate,
}: Base<T> & { minDate?: Dayjs; maxDate?: Dayjs }) {
  return (
    <Controller
      control={control}
      name={name}
      rules={rules}
      render={({ field, fieldState }) => (
        <DatePicker
          label={label}
          value={(field.value as Dayjs | null) ?? null}
          onChange={(v) => field.onChange(v)}
          disabled={disabled}
          minDate={minDate}
          maxDate={maxDate}
          slotProps={{
            textField: {
              size: 'small',
              fullWidth: true,
              required,
              error: !!fieldState.error,
              helperText: fieldState.error?.message,
            },
          }}
        />
      )}
    />
  );
}

export function CampoRadio<T extends FieldValues>({
  control, name, label, options, disabled, required,
}: Base<T> & { options: { value: string; label: string }[] }) {
  return (
    <Controller
      control={control}
      name={name}
      rules={{ required: required ? 'Obrigatório' : false }}
      render={({ field, fieldState }) => (
        <FormControl error={!!fieldState.error} disabled={disabled}>
          <FormLabel>{label}</FormLabel>
          <RadioGroup row {...field}>
            {options.map((o) => (
              <FormControlLabel key={o.value} value={o.value} control={<Radio />} label={o.label} />
            ))}
          </RadioGroup>
          {fieldState.error && <FormHelperText>{fieldState.error.message}</FormHelperText>}
        </FormControl>
      )}
    />
  );
}

export function CampoCheckbox<T extends FieldValues>({
  control, name, label,
}: Base<T>) {
  return (
    <Controller
      control={control}
      name={name}
      render={({ field }) => (
        <FormControlLabel
          control={<Checkbox checked={!!field.value} onChange={(e) => field.onChange(e.target.checked)} />}
          label={label}
        />
      )}
    />
  );
}

export function Rotulo({ children }: { children: ReactNode }) {
  return <FormLabel sx={{ fontWeight: 600, fontSize: 13, mb: 1, display: 'block' }}>{children}</FormLabel>;
}
