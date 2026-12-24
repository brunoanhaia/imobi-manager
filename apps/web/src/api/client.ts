import axios from 'axios';

export const TOKEN_KEY = 'imobi_token';
export const USER_KEY = 'imobi_user';

export const api = axios.create({ baseURL: '/api' });

api.interceptors.request.use((config) => {
  const token = localStorage.getItem(TOKEN_KEY);
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

api.interceptors.response.use(
  (r) => r,
  (error) => {
    if (error.response?.status === 401) {
      localStorage.removeItem(TOKEN_KEY);
      localStorage.removeItem(USER_KEY);
      if (!window.location.pathname.startsWith('/login')) window.location.href = '/login';
    }
    return Promise.reject(error);
  },
);

/** Erro normalizado a partir do ProblemDetails da API. */
export interface ApiError {
  status: number;
  title: string;
  errors?: Record<string, unknown>;
}

export function apiError(error: unknown): ApiError {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as { title?: string; errors?: Record<string, unknown> } | undefined;
    return {
      status: error.response?.status ?? 500,
      title: data?.title ?? 'Ocorreu um erro inesperado.',
      errors: data?.errors,
    };
  }
  return { status: 500, title: 'Ocorreu um erro inesperado.' };
}
