import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { By } from '@angular/platform-browser';
import { BehaviorSubject } from 'rxjs';
import { History } from './history';
import { AirportService } from '../../shared/services/airport-service';
import { AirportPageHeader } from '../../shared/components/airport-page-header/airport-page-header';

describe('History', () => {
    let component: History;
    let fixture: ComponentFixture<History>;
    let params: BehaviorSubject<{ icao: string }>;

    beforeEach(async () => {
        params = new BehaviorSubject({ icao: 'EHAM' });
        await TestBed.configureTestingModule({
            imports: [History],
            providers: [
                provideHttpClient(),
                provideHttpClientTesting(),
                provideNativeDateAdapter(),
                { provide: ActivatedRoute, useValue: { params } },
                { provide: Router, useValue: { navigate: () => Promise.resolve(true) } },
            ],
        }).compileComponents();

        TestBed.inject(AirportService).initializeAirports();
        TestBed.inject(HttpTestingController).expectOne('/api/airport').flush({
            airports: [
                { icao: 'EHAM', name: 'Schiphol', source: 'KNMI', hasHistory: true },
                { icao: 'EHWO', name: 'Woensdrecht', source: 'AviationWeather.gov', hasHistory: false },
            ],
        });
        fixture = TestBed.createComponent(History);
        component = fixture.componentInstance;
        await fixture.whenStable();
    });

    it('should create', () => {
        expect(component).toBeTruthy();
        expect(fixture.nativeElement.textContent).toContain('METAR');
        expect(fixture.nativeElement.textContent).toContain('TAF');
        expect(fixture.nativeElement.querySelector('app-airport-page-header')).not.toBeNull();
    });

    it('reloads airports and the active tab history when refresh is clicked', () => {
        const http = TestBed.inject(HttpTestingController);
        const airportService = TestBed.inject(AirportService);
        const initializeAirports = vi.spyOn(airportService, 'initializeAirports');
        http.match((req) => req.url.startsWith('/api/metar/EHAM')).forEach((req) => req.flush({}));

        const header = fixture.debugElement.query(By.directive(AirportPageHeader)).componentInstance as AirportPageHeader;
        header.refreshClicked.emit();
        fixture.detectChanges();

        expect(initializeAirports).toHaveBeenCalledOnce();
        expect(http.match((req) => req.url.startsWith('/api/metar/EHAM')).length).toBe(1);
    });

    it('cancels the active history request and shows no tabs for an external station', async () => {
        const http = TestBed.inject(HttpTestingController);
        const request = http.expectOne((req) => req.url.startsWith('/api/metar/EHAM'));

        params.next({ icao: 'EHWO' });
        fixture.detectChanges();
        await fixture.whenStable();

        expect(request.cancelled).toBe(true);
        expect(http.match((req) => req.url.startsWith('/api/metar/EHWO') || req.url.startsWith('/api/taf/EHWO'))).toHaveLength(0);
        expect(fixture.nativeElement.querySelector('mat-tab-group')).toBeNull();
    });

    it('does not request history on direct navigation to an external station', async () => {
        const http = TestBed.inject(HttpTestingController);
        const request = http.expectOne((req) => req.url.startsWith('/api/metar/EHAM'));
        fixture.destroy();
        expect(request.cancelled).toBe(true);

        params.next({ icao: 'EHWO' });
        fixture = TestBed.createComponent(History);
        fixture.detectChanges();
        await fixture.whenStable();

        expect(http.match((req) => req.url.startsWith('/api/metar/') || req.url.startsWith('/api/taf/'))).toHaveLength(0);
        expect(fixture.nativeElement.querySelector('mat-tab-group')).toBeNull();
    });
});
