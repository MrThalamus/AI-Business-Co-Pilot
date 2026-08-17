import { apiFetch } from '@/lib/api/client';
import type { CalibrationQuestion, CalibrationStatusResponse, SubmitCalibrationRequest } from '@/types/api';

const BASE = '/api/style-calibration';

export function getQuestions(): Promise<CalibrationQuestion[]> {
  return apiFetch<CalibrationQuestion[]>(`${BASE}/questions`);
}

export function getStatus(): Promise<CalibrationStatusResponse> {
  return apiFetch<CalibrationStatusResponse>(`${BASE}/status`);
}

export function submitAnswers(request: SubmitCalibrationRequest): Promise<CalibrationStatusResponse> {
  return apiFetch<CalibrationStatusResponse>(`${BASE}/answers`, { method: 'POST', body: request });
}
