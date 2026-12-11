import { Component, input, signal } from '@angular/core';
import { MatCard, MatCardContent, MatCardHeader, MatCardSubtitle } from '@angular/material/card';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { AirportDetails } from '../../../../../../shared/models/airport/airport-details';
import { DecodedMetar } from './decoded-metar/decoded-metar';
import { DecodedTaf } from './decoded-taf/decoded-taf';

@Component({
    selector: 'app-decoded-observations',
    imports: [
        DecodedMetar,
        MatCard,
        MatCardContent,
        MatCardHeader,
        MatCardSubtitle,
        MatButtonToggleModule,
        DecodedTaf
    ],
    templateUrl: './decoded-observations.html',
    styleUrl: './decoded-observations.scss',
})
export class DecodedObservations {
    public airportDetails = input.required<AirportDetails>();

    protected selectedReport = signal<'metar' | 'taf'>('metar');
}
