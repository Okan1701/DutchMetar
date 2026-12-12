import { Component, input, signal } from '@angular/core';
import { MatCard, MatCardContent, MatCardFooter, MatCardHeader, MatCardSubtitle } from '@angular/material/card';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { AirportDetails } from '../../../../../../shared/models/airport/airport-details';
import { DecodedMetar } from './decoded-metar/decoded-metar';
import { DecodedTaf } from './decoded-taf/decoded-taf';
import { MatIcon } from '@angular/material/icon';

@Component({
    selector: 'app-decoded-observations',
    imports: [
        DecodedMetar,
        MatCard,
        MatCardContent,
        MatCardHeader,
        MatCardSubtitle,
        MatButtonToggleModule,
        DecodedTaf,
        MatCardFooter,
        MatIcon,
    ],
    templateUrl: './decoded-observations.html',
    styleUrl: './decoded-observations.scss',
})
export class DecodedObservations {
    public airportDetails = input.required<AirportDetails>();

    protected selectedReport = signal<'metar' | 'taf'>('metar');
}
