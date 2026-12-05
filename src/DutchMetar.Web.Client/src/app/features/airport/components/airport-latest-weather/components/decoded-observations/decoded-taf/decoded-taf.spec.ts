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

    it.each([
        {
            rawTaf: 'TAF EHAM 051100Z 0512/0618 24012KT 9999 SCT020 TEMPO 0514/0518 4000 RA',
            issuedAt: '2026-12-05T12:00:00+01:00',
            expected: 'General forecast between 12/05 12:00z to 12/06 18:00z',
        },
        {
            rawTaf: 'TAF AMD EHAM 311100Z 3112/0118 24012KT 9999 SCT020',
            issuedAt: '2026-12-31T11:00:00Z',
            expected: 'General forecast between 12/31 12:00z to 01/01 18:00z',
        },
        {
            rawTaf: 'EHAM 312300Z 0100/0124 24012KT 9999 SCT020',
            issuedAt: '2026-12-31T23:00:00Z',
            expected: 'General forecast between 01/01 00:00z to 01/02 00:00z',
        },
    ])(
        'should display the UTC validity window for $rawTaf',
        async ({ rawTaf, issuedAt, expected }) => {
            fixture.componentRef.setInput('airportDetails', {
                icao: 'EHAM',
                meteoCondition: MeteoCondition.None,
                lastUpdated: new Date(),
                latestForecast: { rawTaf, issuedAt },
            });
            fixture.detectChanges();
            await fixture.whenStable();

            const element: HTMLElement = fixture.nativeElement;
            expect(element.querySelector('.label')?.textContent?.trim().replace(/\s+/g, ' ')).toBe(
                expected,
            );
        },
    );

    it.each([
        undefined,
        { rawTaf: 'TAF EHAM 051100Z NIL', issuedAt: '2026-12-05T11:00:00Z' },
        { rawTaf: 'TAF EHAM 051100Z 0512/0618', issuedAt: 'invalid' },
        { rawTaf: 'TAF EHAM 051100Z 0512/0618' },
        { rawTaf: 'TAF EHAM 281100Z 3012/3118', issuedAt: '2026-02-28T11:00:00Z' },
        { rawTaf: 'TAF EHAM 051100Z 0525/0618', issuedAt: '2026-12-05T11:00:00Z' },
    ])(
        'should show an unavailable label when the validity cannot be determined: %j',
        async (latestForecast) => {
            fixture.componentRef.setInput('airportDetails', {
                icao: 'EHAM',
                meteoCondition: MeteoCondition.None,
                lastUpdated: new Date(),
                latestForecast,
            });
            fixture.detectChanges();
            await fixture.whenStable();

            const element: HTMLElement = fixture.nativeElement;
            expect(element.querySelector('.label')?.textContent?.trim()).toBe('General forecast');
        },
    );

    it.each([' ', '\n    '])(
        'should display the general forecast line with %j separators',
        async (separator) => {
            fixture.componentRef.setInput('airportDetails', {
                icao: 'EHRD',
                meteoCondition: MeteoCondition.None,
                lastUpdated: new Date(),
                latestForecast: {
                    issuedAt: '2026-11-15T04:58:00Z',
                    rawTaf: [
                        'TAF EHRD 150458Z 1506/1612 03006KT CAVOK',
                        'PROB30 TEMPO 1506/1511 -SHRA FEW080CB',
                        'BECMG 1512/1514 02012KT=',
                    ].join(separator),
                },
            });
            fixture.detectChanges();
            await fixture.whenStable();

            const element: HTMLElement = fixture.nativeElement;
            expect(element.querySelector('.general-line')?.textContent?.trim()).toBe(
                'TAF EHRD 150458Z 1506/1612 03006KT CAVOK',
            );
            expect(component['changeForecastLines']()).toEqual([
                {
                    rawText: 'PROB30 TEMPO 1506/1511 -SHRA FEW080CB',
                    probability: 30,
                    trend: 'TEMPO',
                    from: new Date('2026-11-15T06:00:00Z'),
                    to: new Date('2026-11-15T11:00:00Z'),
                    ceilings: [{ type: 'FEW', altitude: 8000 }],
                },
                {
                    rawText: 'BECMG 1512/1514 02012KT',
                    trend: 'BECMG',
                    from: new Date('2026-11-15T12:00:00Z'),
                    to: new Date('2026-11-15T14:00:00Z'),
                    windDirection: 20,
                    windSpeed: 12,
                },
            ]);
        },
    );

    it('should decode change lines with bounded FM windows and unresolvable periods', () => {
        fixture.componentRef.setInput('airportDetails', {
            icao: 'EHAM',
            meteoCondition: MeteoCondition.None,
            lastUpdated: new Date(),
            latestForecast: {
                issuedAt: '2026-12-31T11:00:00Z',
                rawTaf: 'TAF EHAM 311100Z 3112/0118 24012KT 9999 BKN020 FM010030 VRB03KT 0800 FG PROB40 0102/0104 +RA TEMPO 2512/2514 4000 RA FM010600 00000KT NSC=',
            },
        });

        expect(component['generalForecastLine']()).toEqual({
            rawText: 'TAF EHAM 311100Z 3112/0118 24012KT 9999 BKN020',
            from: new Date('2026-12-31T12:00:00Z'),
            to: new Date('2027-01-01T18:00:00Z'),
            windDirection: 240,
            windSpeed: 12,
            visibility: 9999,
            ceilings: [{ type: 'BKN', altitude: 2000 }],
        });
        expect(component['changeForecastLines']()).toEqual([
            {
                rawText: 'FM010030 VRB03KT 0800 FG',
                from: new Date('2027-01-01T00:30:00Z'),
                to: new Date('2027-01-01T06:00:00Z'),
                windSpeed: 3,
                visibility: 800,
            },
            {
                rawText: 'PROB40 0102/0104 +RA',
                probability: 40,
                from: new Date('2027-01-01T02:00:00Z'),
                to: new Date('2027-01-01T04:00:00Z'),
            },
            { rawText: 'TEMPO 2512/2514 4000 RA', trend: 'TEMPO', visibility: 4000 },
            {
                rawText: 'FM010600 00000KT NSC',
                from: new Date('2027-01-01T06:00:00Z'),
                to: new Date('2027-01-01T18:00:00Z'),
                windDirection: 0,
                windSpeed: 0,
            },
        ]);
    });
});
