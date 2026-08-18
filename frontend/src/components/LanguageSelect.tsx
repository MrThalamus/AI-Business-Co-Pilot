'use client';

import type { AiLanguage } from '@/types/api';

const LABELS: Record<AiLanguage, string> = {
  bangla: 'Bangla',
  banglish: 'Banglish',
  english: 'English',
};

export function LanguageSelect({
  value,
  onChange,
  className,
}: {
  value: AiLanguage;
  onChange: (value: AiLanguage) => void;
  className?: string;
}) {
  return (
    <select
      value={value}
      onChange={(e) => onChange(e.target.value as AiLanguage)}
      className={className}
      aria-label="AI generation language"
    >
      {(Object.keys(LABELS) as AiLanguage[]).map((lang) => (
        <option key={lang} value={lang}>
          {LABELS[lang]}
        </option>
      ))}
    </select>
  );
}
