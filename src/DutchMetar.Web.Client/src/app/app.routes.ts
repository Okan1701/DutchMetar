import { Routes } from '@angular/router';
import { Home } from "./features/home/home";

export const routes: Routes = [
    {
        path: '',
        component: Home,
    },
    {
        path: 'airport/:icao',
        loadComponent: () => import('./features/airport/airport').then((m) => m.Airport),
    },
    {
        path: 'history/:icao',
        loadComponent: () => import('./features/history/history').then((m) => m.History),
    },
];
