import { link } from './search-test-data';
import { placeLabel, sameOffer } from './search-text';

describe('search-text', () => {
  it('JOB_008_place_shows_regions_in_spanish_and_short_country_lists', () => {
    expect(placeLabel(link({ countries: [], regions: ['WORLDWIDE'] }))).toBe('Todo el mundo');
    expect(placeLabel(link({ countries: ['US', 'CA'], regions: ['LATAM', 'EUROPE'] }))).toBe(
      'Latinoamérica, Europa, US, CA',
    );
    const many = ['AR', 'BO', 'BR', 'CL', 'CO', 'CR', 'EC', 'MX', 'PE', 'UY'];
    expect(placeLabel(link({ countries: many, regions: [] }))).toBe(
      'AR, BO, BR, CL, CO y 5 países más',
    );
    expect(placeLabel(link({ countries: [], regions: [] }))).toBe('Ubicación no indicada');
  });

  it('JOB_008_alternate_link_subtitle_ignores_case', () => {
    const main = link({ title: 'Senior React Developer', company: 'lemon.io' });

    expect(sameOffer(main, link({ title: 'Senior React Developer', company: 'Lemon.io ' }))).toBe(
      true,
    );
    expect(sameOffer(main, link({ title: 'Senior React Developer', company: 'Globex' }))).toBe(
      false,
    );
  });
});
