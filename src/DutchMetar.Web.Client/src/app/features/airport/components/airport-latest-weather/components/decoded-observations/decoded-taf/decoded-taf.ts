import { Component, input } from '@angular/core';
import { AirportDetails } from '../../../../../../../shared/models/airport/airport-details';

@Component({
    imports: [],
    selector: 'app-decoded-taf',
    styleUrl: './decoded-taf.scss',
    templateUrl: './decoded-taf.html',
})
export class DecodedTaf {
    public airportDetails = input.required<AirportDetails>();
}
