import { Pipe, PipeTransform, inject } from '@angular/core';
import { TranslationService } from '@core/i18n/translation.service';

@Pipe({
  name: 'translate',
  pure: false
})
export class TranslatePipe implements PipeTransform {
  private readonly i18n = inject(TranslationService);

  private lastKey: string | null | undefined;
  private lastLang: string | null = null;
  private lastParamsKey: string | null = null;
  private lastOutput = '';

  transform(key: string | null | undefined, params?: Record<string, string | number>): string {
    if (!key) return '';
    const lang = this.i18n.currentLang();
    const paramsKey = params ? JSON.stringify(params) : null;

    if (key === this.lastKey && lang === this.lastLang && paramsKey === this.lastParamsKey) {
      return this.lastOutput;
    }

    this.lastKey = key;
    this.lastLang = lang;
    this.lastParamsKey = paramsKey;
    this.lastOutput = this.i18n.translate(key, params);
    return this.lastOutput;
  }
}
