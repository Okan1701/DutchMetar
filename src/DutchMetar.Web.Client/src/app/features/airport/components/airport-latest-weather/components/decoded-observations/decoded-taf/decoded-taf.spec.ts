import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DecodedTaf } from './decoded-taf';
import { MeteoCondition } from '../../../../../../../shared/types/meteo-condition';

describe('DecodedTaf', () => {
    let component: DecodedTaf;
    let fixture: ComponentFixture<DecodedTaf>;

    beforeEach(async () => {
        await TestBed.configureTestingModule({
            imports: [DecodedTaf],
        }).compileComponents();

        fixture = TestBed.createComponent(DecodedTaf);
        component = fixture.componentInstance;
        fixture.componentRef.setInput('airportDetails', {
            icao: 'EHAM',
            meteoCondition: MeteoCondition.None,
            lastUpdated: new Date(),
        });
        await fixture.whenStable();
    });

    it('should create', () => {
        expect(component).toBeTruthy();
    });
});
