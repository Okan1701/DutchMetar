import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, input } from '@angular/core';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatRipple } from '@angular/material/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { TafForecastType } from '../../../../../../../../shared/enums/taf-forecast-type';
import { AirportForecastDetail } from '../../../../../../../../shared/models/airport/airport-forecast-detail';
import { CeilingtypePipe } from '../../../../../../../../shared/pipes/ceilingtype-pipe';
import { HeadingPipe } from '../../../../../../../../shared/pipes/heading-pipe';

@Component({
    imports: [DatePipe, DecimalPipe, MatRipple, CeilingtypePipe, HeadingPipe],
    selector: 'app-decoded-taf-line',
    styleUrl: './decoded-taf-line.scss',
    templateUrl: './decoded-taf-line.html',
})
export class DecodedTafLine {
    public taf = input.required<AirportForecastDetail>();

    private readonly clipboard = inject(Clipboard);
    private readonly snackBar = inject(MatSnackBar);

    protected trend = computed(() => {
        switch (this.taf().forecastType) {
            case TafForecastType.Tempo:
                return 'TEMPO';
            case TafForecastType.Becoming:
                return 'BECMG';
            case TafForecastType.From:
                return 'FM';
            default:
                return undefined;
        }
    });

    protected hasBadge = computed(
        () =>
            this.taf().probabilityPercent != null ||
            this.trend() !== undefined ||
            this.taf().validFrom != null ||
            this.taf().validTo != null,
    );

    protected hasWind = computed(
        () => this.taf().windDirection != null && this.taf().windSpeedKnots != null,
    );

    protected hasVisibility = computed(() => this.taf().visibilityMeters != null);

    protected sortedCeilings = computed(() =>
        [...this.taf().ceilings].sort((x, y) => x.type - y.type),
    );

    protected hasClouds = computed(
        () =>
            this.taf().isCavok ||
            this.sortedCeilings().length > 0 ||
            this.taf().noCloudsDetected,
    );

    protected hasWeather = computed(() => !!this.taf().weatherTokens);

    protected copyToClipboard(line: HTMLElement): void {
        let text = line.innerText || line.textContent?.replace(/\s+/g, ' ').trim() || '';
        if (this.clipboard.copy(text)) {
            this.snackBar.open('Value copied to clipboard!', undefined, {
                duration: 2000,
            });
        } else {
            this.snackBar.open('Could not copy to clipboard.', undefined, {
                duration: 2000,
            });
        }
    }
}
