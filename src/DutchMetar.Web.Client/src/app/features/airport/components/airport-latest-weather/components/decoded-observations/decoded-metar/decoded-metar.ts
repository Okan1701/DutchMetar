import { Component, computed, inject, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatIcon } from '@angular/material/icon';
import { MatRipple } from '@angular/material/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { AirportDetails } from '../../../../../../../shared/models/airport/airport-details';
import { CeilingtypePipe } from '../../../../../../../shared/pipes/ceilingtype-pipe';
import { HeadingPipe } from '../../../../../../../shared/pipes/heading-pipe';
import { LatestWeatherValueCard } from '../latest-weather-value-card/latest-weather-value-card';

@Component({
    selector: 'app-decoded-metar',
    imports: [DecimalPipe, MatIcon, MatRipple, CeilingtypePipe, HeadingPipe, LatestWeatherValueCard],
    templateUrl: './decoded-metar.html',
    styleUrl: './decoded-metar.scss',
})
export class DecodedMetar {
    public airportDetails = input.required<AirportDetails>();

    protected latestWeather = computed(() => this.airportDetails().latestWeather);
    protected sortedCeilings = computed(() => {
        let ceilings = this.latestWeather()?.ceilings ?? [];
        return [...ceilings].sort((x, y) => x.type - y.type);
    });

    protected issuedAt = computed(() => {
        let issuedAtString = this.latestWeather()?.issuedAt;
        if (!issuedAtString) return undefined;

        let issuedAtDate = new Date(issuedAtString);

        if (issuedAtDate && isNaN(issuedAtDate.valueOf())) {
            return undefined;
        }

        return issuedAtDate.toISOString().slice(11, 16);
    });

    protected isMaxVisibility = computed(() => {
        // KNMI uses a max value of 10000 km visibility while their raw METAR only goes up to 9999
        let visibility = this.latestWeather()?.visibilityMeters;
        if (!visibility) return false;
        return visibility > 9999;
    });

    private readonly clipboard: Clipboard = inject(Clipboard);
    private readonly snackBar: MatSnackBar = inject(MatSnackBar);

    protected copyCeilingsToClipboard(text: string): void {
        if (this.clipboard.copy(text)) {
            this.snackBar.open('Ceilings copied to clipboard!', undefined, {
                duration: 2000,
            });
        } else {
            this.snackBar.open('Could not copy ceilings to clipboard.', undefined, {
                duration: 2000,
            });
        }
    }
}
