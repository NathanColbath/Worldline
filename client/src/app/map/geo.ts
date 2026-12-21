/**
 * Real-world geography for the modern map: the projection the map was built with (Natural Earth 1, fitted to the
 * 2400x1200 map), extra towns, the busiest airports, container ports and the sea lanes between them.
 */

/** Natural Earth 1 projection, fitted to world.json (max error under 0.1 map units). */
export function project(lon: number, lat: number): [number, number] {
  const l = lon * Math.PI / 180, f = lat * Math.PI / 180, f2 = f * f, f4 = f2 * f2;
  const x = l * (0.8707 - 0.131979 * f2 + f4 * (-0.013791 + f4 * (0.003971 * f2 - 0.001529 * f4)));
  const y = f * (1.007226 + f2 * (0.015085 + f4 * (-0.044475 + 0.028874 * f2 - 0.005916 * f4)));
  return [438.7152 * x + 1195.4771, -438.7004 * y + 687.8416];
}

/** Towns beyond the capitals and big cities already in the map file: [name, lon, lat, tier]. Tier 2 shows sooner than 3. */
export const TOWNS: [string, number, number, 2 | 3][] = [
  // North America
  ['Philadelphia', -75.16, 39.95, 2], ['Phoenix', -112.07, 33.45, 2], ['San Diego', -117.16, 32.72, 2], ['Detroit', -83.05, 42.33, 2],
  ['Minneapolis', -93.27, 44.98, 2], ['St. Louis', -90.2, 38.63, 3], ['Kansas City', -94.58, 39.1, 3], ['New Orleans', -90.07, 29.95, 3],
  ['Las Vegas', -115.14, 36.17, 3], ['Salt Lake City', -111.89, 40.76, 3], ['Portland', -122.68, 45.52, 3], ['Charlotte', -80.84, 35.23, 3],
  ['Nashville', -86.78, 36.16, 3], ['Pittsburgh', -79.99, 40.44, 3], ['Cleveland', -81.69, 41.5, 3], ['Indianapolis', -86.16, 39.77, 3],
  ['Albuquerque', -106.65, 35.08, 3], ['El Paso', -106.49, 31.76, 3], ['San Antonio', -98.49, 29.42, 2], ['Austin', -97.74, 30.27, 3],
  ['Jacksonville', -81.66, 30.33, 3], ['Tampa', -82.46, 27.95, 3], ['Omaha', -95.94, 41.26, 3], ['Boise', -116.2, 43.62, 3],
  ['Billings', -108.5, 45.78, 3], ['Fargo', -96.79, 46.88, 3], ['Edmonton', -113.49, 53.55, 3], ['Winnipeg', -97.14, 49.9, 3],
  ['Regina', -104.62, 50.45, 3], ['Quebec City', -71.21, 46.81, 3], ['Halifax', -63.57, 44.65, 3], ['Fairbanks', -147.72, 64.84, 3],
  ['Tijuana', -117.04, 32.51, 3], ['Puebla', -98.21, 19.04, 3], ['Chihuahua', -106.09, 28.63, 3], ['Mérida', -89.62, 20.97, 3],
  ['Hermosillo', -110.96, 29.07, 3], ['Veracruz', -96.13, 19.17, 3],
  // Central America and Caribbean
  ['San Pedro Sula', -88.03, 15.5, 3], ['Santiago de Cuba', -75.82, 20.02, 3], ['Colón', -79.9, 9.36, 3],
  // South America
  ['Belo Horizonte', -43.94, -19.92, 2], ['Brasília', -47.88, -15.79, 3], ['Salvador', -38.5, -12.97, 2], ['Fortaleza', -38.54, -3.72, 2],
  ['Recife', -34.88, -8.05, 2], ['Porto Alegre', -51.23, -30.03, 2], ['Curitiba', -49.27, -25.43, 2], ['Manaus', -60.02, -3.12, 3],
  ['Belém', -48.5, -1.46, 3], ['Goiânia', -49.25, -16.68, 3], ['Campo Grande', -54.62, -20.44, 3], ['Cuiabá', -56.1, -15.6, 3],
  ['Córdoba', -64.18, -31.42, 2], ['Rosario', -60.64, -32.95, 3], ['Mendoza', -68.83, -32.89, 3], ['Bahía Blanca', -62.27, -38.72, 3],
  ['Comodoro Rivadavia', -67.48, -45.86, 3], ['Valparaíso', -71.62, -33.05, 3], ['Concepción', -73.05, -36.83, 3], ['Antofagasta', -70.4, -23.65, 3],
  ['Arequipa', -71.54, -16.41, 3], ['Trujillo', -79.03, -8.11, 3], ['Guayaquil', -79.89, -2.19, 2], ['Medellín', -75.56, 6.24, 2],
  ['Cali', -76.53, 3.45, 2], ['Barranquilla', -74.8, 10.96, 3], ['Maracaibo', -71.64, 10.65, 3], ['Santa Cruz', -63.18, -17.78, 3],
  ['Ciudad del Este', -54.61, -25.51, 3],
  // Europe
  ['Birmingham', -1.89, 52.49, 2], ['Manchester', -2.24, 53.48, 2], ['Glasgow', -4.25, 55.86, 3], ['Leeds', -1.55, 53.8, 3],
  ['Bristol', -2.59, 51.45, 3], ['Lyon', 4.84, 45.76, 2], ['Toulouse', 1.44, 43.6, 3], ['Lille', 3.06, 50.63, 3], ['Nantes', -1.55, 47.22, 3],
  ['Strasbourg', 7.75, 48.57, 3], ['Nice', 7.26, 43.7, 3], ['Bordeaux', -0.58, 44.84, 3], ['Cologne', 6.96, 50.94, 2], ['Stuttgart', 9.18, 48.78, 3],
  ['Düsseldorf', 6.77, 51.23, 3], ['Leipzig', 12.37, 51.34, 3], ['Dresden', 13.74, 51.05, 3], ['Hanover', 9.73, 52.37, 3], ['Nuremberg', 11.08, 49.45, 3],
  ['Rotterdam', 4.48, 51.92, 3], ['Antwerp', 4.4, 51.22, 3], ['Seville', -5.98, 37.39, 3], ['Valencia', -0.38, 39.47, 3], ['Bilbao', -2.93, 43.26, 3],
  ['Zaragoza', -0.88, 41.65, 3], ['Málaga', -4.42, 36.72, 3], ['Porto', -8.61, 41.15, 3], ['Turin', 7.69, 45.07, 3], ['Florence', 11.26, 43.77, 3],
  ['Bologna', 11.34, 44.49, 3], ['Venice', 12.32, 45.44, 3], ['Palermo', 13.36, 38.12, 3], ['Bari', 16.87, 41.12, 3], ['Genoa', 8.93, 44.41, 3],
  ['Zurich', 8.54, 47.38, 3], ['Geneva', 6.14, 46.2, 3], ['Gothenburg', 11.97, 57.71, 3], ['Malmö', 13.0, 55.6, 3], ['Bergen', 5.32, 60.39, 3],
  ['Trondheim', 10.4, 63.43, 3], ['Tampere', 23.76, 61.5, 3], ['Kraków', 19.94, 50.06, 3], ['Wrocław', 17.04, 51.11, 3], ['Gdańsk', 18.65, 54.35, 3],
  ['Poznań', 16.93, 52.41, 3], ['Brno', 16.61, 49.2, 3], ['Graz', 15.44, 47.07, 3], ['Cluj-Napoca', 23.6, 46.77, 3], ['Constanța', 28.63, 44.17, 3],
  ['Thessaloniki', 22.94, 40.64, 3], ['Plovdiv', 24.75, 42.14, 3], ['Split', 16.44, 43.51, 3], ['Kharkiv', 36.23, 49.99, 2], ['Odesa', 30.72, 46.48, 2],
  ['Dnipro', 35.05, 48.46, 3], ['Lviv', 24.03, 49.84, 3], ['Minsk', 27.56, 53.9, 3], ['Kaunas', 23.9, 54.9, 3],
  // Russia and Central Asia
  ['Nizhny Novgorod', 44.0, 56.33, 3], ['Kazan', 49.11, 55.8, 3], ['Samara', 50.1, 53.2, 3], ['Volgograd', 44.52, 48.71, 3], ['Rostov-on-Don', 39.72, 47.24, 3],
  ['Yekaterinburg', 60.6, 56.84, 2], ['Chelyabinsk', 61.4, 55.16, 3], ['Omsk', 73.37, 54.99, 3], ['Krasnoyarsk', 92.87, 56.01, 3], ['Irkutsk', 104.28, 52.29, 3],
  ['Yakutsk', 129.73, 62.03, 3], ['Khabarovsk', 135.07, 48.48, 3], ['Murmansk', 33.08, 68.97, 3], ['Arkhangelsk', 40.52, 64.54, 3], ['Perm', 56.25, 58.01, 3],
  ['Ufa', 55.96, 54.74, 3], ['Krasnodar', 38.98, 45.04, 3], ['Almaty', 76.95, 43.24, 2], ['Shymkent', 69.6, 42.32, 3], ['Karaganda', 73.1, 49.81, 3],
  ['Samarkand', 66.97, 39.65, 3], ['Bukhara', 64.42, 39.77, 3], ['Mashhad', 59.6, 36.3, 2], ['Isfahan', 51.67, 32.65, 2], ['Shiraz', 52.53, 29.59, 3],
  ['Tabriz', 46.29, 38.08, 3], ['Ahvaz', 48.67, 31.32, 3], ['Herat', 62.2, 34.35, 3], ['Kandahar', 65.7, 31.61, 3],
  // Middle East and North Africa
  ['Istanbul', 28.98, 41.01, 2], ['Izmir', 27.14, 38.42, 3], ['Antalya', 30.71, 36.9, 3], ['Adana', 35.32, 37.0, 3], ['Gaziantep', 37.38, 37.07, 3],
  ['Aleppo', 37.16, 36.2, 3], ['Mosul', 43.13, 36.34, 3], ['Basra', 47.78, 30.51, 3], ['Erbil', 44.01, 36.19, 3], ['Jeddah', 39.19, 21.49, 2],
  ['Mecca', 39.83, 21.42, 3], ['Dammam', 50.1, 26.43, 3], ['Medina', 39.61, 24.47, 3], ['Dubai', 55.27, 25.2, 2], ['Salalah', 54.09, 17.02, 3],
  ['Aden', 45.03, 12.79, 3], ['Alexandria', 29.92, 31.2, 2], ['Port Said', 32.3, 31.26, 3], ['Aswan', 32.9, 24.09, 3], ['Luxor', 32.64, 25.69, 3],
  ['Benghazi', 20.07, 32.12, 3], ['Sfax', 10.76, 34.74, 3], ['Oran', -0.64, 35.7, 3], ['Constantine', 6.61, 36.36, 3], ['Casablanca', -7.59, 33.57, 2],
  ['Marrakesh', -7.99, 31.63, 3], ['Tangier', -5.8, 35.76, 3], ['Port Sudan', 37.22, 19.62, 3],
  // Sub-Saharan Africa
  ['Kano', 8.52, 12.0, 2], ['Ibadan', 3.9, 7.38, 3], ['Port Harcourt', 7.03, 4.82, 3], ['Kumasi', -1.62, 6.69, 3], ['Douala', 9.7, 4.05, 3],
  ['Lubumbashi', 27.48, -11.66, 3], ['Mbuji-Mayi', 23.6, -6.13, 3], ['Kisangani', 25.19, 0.52, 3], ['Mombasa', 39.67, -4.04, 3], ['Dar es Salaam', 39.21, -6.79, 2],
  ['Mwanza', 32.9, -2.52, 3], ['Beira', 34.84, -19.84, 3], ['Bulawayo', 28.58, -20.15, 3], ['Durban', 31.03, -29.86, 2], ['Cape Town', 18.42, -33.92, 2],
  ['Port Elizabeth', 25.6, -33.96, 3], ['Bloemfontein', 26.21, -29.12, 3], ['Walvis Bay', 14.51, -22.96, 3], ['Lobito', 13.55, -12.35, 3], ['Toamasina', 49.4, -18.15, 3],
  ['Timbuktu', -3.0, 16.77, 3], ['Agadez', 7.99, 16.97, 3], ['Djibouti', 43.15, 11.59, 3], ['Hargeisa', 44.06, 9.56, 3],
  // South Asia
  ['Kolkata', 88.36, 22.57, 2], ['Chennai', 80.27, 13.08, 2], ['Bengaluru', 77.59, 12.97, 2], ['Hyderabad', 78.49, 17.39, 2], ['Ahmedabad', 72.57, 23.02, 2],
  ['Pune', 73.86, 18.52, 3], ['Jaipur', 75.79, 26.91, 3], ['Lucknow', 80.95, 26.85, 3], ['Kanpur', 80.33, 26.45, 3], ['Nagpur', 79.09, 21.15, 3],
  ['Patna', 85.14, 25.59, 3], ['Bhopal', 77.41, 23.26, 3], ['Kochi', 76.27, 9.93, 3], ['Visakhapatnam', 83.22, 17.69, 3], ['Srinagar', 74.8, 34.08, 3],
  ['Guwahati', 91.74, 26.14, 3], ['Lahore', 74.34, 31.55, 2], ['Faisalabad', 73.08, 31.42, 3], ['Peshawar', 71.58, 34.01, 3], ['Quetta', 67.0, 30.18, 3],
  ['Multan', 71.52, 30.16, 3], ['Chittagong', 91.78, 22.36, 3], ['Kandy', 80.64, 7.29, 3], ['Pokhara', 83.99, 28.21, 3],
  // East Asia
  ['Guangzhou', 113.26, 23.13, 2], ['Shenzhen', 114.06, 22.54, 2], ['Chengdu', 104.07, 30.57, 2], ['Chongqing', 106.55, 29.56, 2], ['Wuhan', 114.31, 30.59, 2],
  ['Tianjin', 117.2, 39.08, 2], ["Xi'an", 108.94, 34.34, 2], ['Hangzhou', 120.16, 30.27, 2], ['Nanjing', 118.8, 32.06, 2], ['Shenyang', 123.43, 41.8, 2],
  ['Harbin', 126.53, 45.8, 3], ['Qingdao', 120.38, 36.07, 3], ['Zhengzhou', 113.63, 34.75, 3], ['Changsha', 112.94, 28.23, 3], ['Kunming', 102.83, 24.88, 3],
  ['Xiamen', 118.09, 24.48, 3], ['Fuzhou', 119.3, 26.08, 3], ['Nanning', 108.37, 22.82, 3], ['Lanzhou', 103.83, 36.06, 3], ['Ürümqi', 87.62, 43.83, 3],
  ['Kashgar', 75.99, 39.47, 3], ['Lhasa', 91.13, 29.65, 3], ['Hohhot', 111.75, 40.84, 3], ['Dalian', 121.61, 38.91, 3], ['Changchun', 125.32, 43.82, 3],
  ['Taiyuan', 112.55, 37.87, 3], ['Hefei', 117.23, 31.82, 3], ['Hong Kong', 114.17, 22.32, 2], ['Kaohsiung', 120.31, 22.63, 3], ['Busan', 129.08, 35.18, 2],
  ['Daegu', 128.6, 35.87, 3], ['Osaka', 135.5, 34.69, 2], ['Nagoya', 136.91, 35.18, 2], ['Fukuoka', 130.4, 33.59, 3], ['Sapporo', 141.35, 43.06, 3],
  ['Sendai', 140.87, 38.27, 3], ['Hiroshima', 132.46, 34.39, 3], ['Hamhung', 127.54, 39.92, 3], ['Erdenet', 104.08, 49.03, 3], ['Vladivostok', 131.89, 43.12, 3],
  // Southeast Asia and Oceania
  ['Ho Chi Minh City', 106.63, 10.82, 2], ['Haiphong', 106.68, 20.86, 3], ['Da Nang', 108.2, 16.05, 3], ['Chiang Mai', 98.99, 18.79, 3], ['Surabaya', 112.75, -7.25, 2],
  ['Bandung', 107.61, -6.91, 3], ['Medan', 98.67, 3.6, 3], ['Makassar', 119.43, -5.15, 3], ['Palembang', 104.76, -2.98, 3], ['Balikpapan', 116.83, -1.27, 3],
  ['Cebu', 123.89, 10.32, 3], ['Davao', 125.61, 7.07, 3], ['Penang', 100.33, 5.41, 3], ['Mandalay', 96.08, 21.96, 3], ['Kuching', 110.35, 1.55, 3],
  ['Melbourne', 144.96, -37.81, 2], ['Brisbane', 153.03, -27.47, 2], ['Perth', 115.86, -31.95, 2], ['Adelaide', 138.6, -34.93, 3], ['Darwin', 130.84, -12.46, 3],
  ['Cairns', 145.77, -16.92, 3], ['Alice Springs', 133.88, -23.7, 3], ['Townsville', 146.82, -19.26, 3], ['Hobart', 147.33, -42.88, 3], ['Christchurch', 172.64, -43.53, 3],
  ['Auckland', 174.76, -36.85, 2], ['Port Moresby', 147.18, -9.44, 3],
];

/** Busiest airports: [city, lon, lat, nation]. Flights run between these. */
export const AIRPORTS: [string, number, number, string][] = [
  ['Atlanta', -84.43, 33.64, 'USA'], ['Chicago', -87.9, 41.98, 'USA'], ['Los Angeles', -118.41, 33.94, 'USA'], ['New York', -73.78, 40.64, 'USA'],
  ['Dallas', -97.04, 32.9, 'USA'], ['Denver', -104.67, 39.86, 'USA'], ['San Francisco', -122.38, 37.62, 'USA'], ['Miami', -80.29, 25.8, 'USA'],
  ['Seattle', -122.31, 47.45, 'USA'], ['Honolulu', -157.92, 21.32, 'USA'], ['Toronto', -79.63, 43.68, 'CAN'], ['Vancouver', -123.18, 49.19, 'CAN'],
  ['Mexico City', -99.07, 19.44, 'MEX'], ['Panama City', -79.38, 9.07, 'PAN'], ['Bogotá', -74.15, 4.7, 'COL'], ['Lima', -77.11, -12.02, 'PER'],
  ['São Paulo', -46.47, -23.43, 'BRA'], ['Rio de Janeiro', -43.25, -22.81, 'BRA'], ['Buenos Aires', -58.54, -34.82, 'ARG'], ['Santiago', -70.79, -33.39, 'CHL'],
  ['London', -0.45, 51.47, 'GBR'], ['Paris', 2.55, 49.01, 'FRA'], ['Frankfurt', 8.57, 50.04, 'DEU'], ['Amsterdam', 4.76, 52.31, 'NLD'],
  ['Madrid', -3.57, 40.49, 'ESP'], ['Rome', 12.25, 41.8, 'ITA'], ['Munich', 11.79, 48.35, 'DEU'], ['Zurich', 8.55, 47.46, 'CHE'],
  ['Istanbul', 28.75, 41.26, 'TUR'], ['Moscow', 37.41, 55.97, 'RUS'], ['Warsaw', 20.97, 52.17, 'POL'], ['Stockholm', 17.92, 59.65, 'SWE'],
  ['Athens', 23.94, 37.94, 'GRC'], ['Lisbon', -9.13, 38.77, 'PRT'], ['Dublin', -6.27, 53.43, 'IRL'], ['Vienna', 16.57, 48.11, 'AUT'],
  ['Dubai', 55.36, 25.25, 'ARE'], ['Doha', 51.61, 25.27, 'QAT'], ['Riyadh', 46.7, 24.96, 'SAU'], ['Tehran', 51.15, 35.42, 'IRN'],
  ['Cairo', 31.41, 30.11, 'EGY'], ['Addis Ababa', 38.8, 8.98, 'ETH'], ['Nairobi', 36.93, -1.32, 'KEN'], ['Lagos', 3.32, 6.58, 'NGA'],
  ['Johannesburg', 28.24, -26.14, 'ZAF'], ['Casablanca', -7.59, 33.37, 'MAR'], ['Delhi', 77.1, 28.56, 'IND'], ['Mumbai', 72.87, 19.09, 'IND'],
  ['Karachi', 67.16, 24.91, 'PAK'], ['Dhaka', 90.4, 23.84, 'BGD'], ['Bangkok', 100.75, 13.69, 'THA'], ['Singapore', 103.99, 1.36, 'SGP'],
  ['Kuala Lumpur', 101.71, 2.75, 'MYS'], ['Jakarta', 106.66, -6.13, 'IDN'], ['Manila', 121.02, 14.51, 'PHL'], ['Hong Kong', 113.92, 22.31, 'CHN'],
  ['Beijing', 116.6, 40.08, 'CHN'], ['Shanghai', 121.81, 31.14, 'CHN'], ['Guangzhou', 113.3, 23.39, 'CHN'], ['Chengdu', 103.95, 30.58, 'CHN'],
  ['Tokyo', 140.39, 35.77, 'JPN'], ['Osaka', 135.24, 34.43, 'JPN'], ['Seoul', 126.45, 37.46, 'KOR'], ['Taipei', 121.23, 25.08, 'TWN'],
  ['Sydney', 151.18, -33.94, 'AUS'], ['Melbourne', 144.84, -37.67, 'AUS'], ['Perth', 115.97, -31.94, 'AUS'], ['Auckland', 174.79, -37.01, 'NZL'],
  ['Almaty', 77.04, 43.35, 'KAZ'], ['Tashkent', 69.28, 41.26, 'UZB'], ['Novosibirsk', 82.65, 55.01, 'RUS'], ['Anchorage', -149.99, 61.17, 'USA'],
];

/** Container ports: [name, lon, lat, nation]. Cargo ships run between ports of trading nations. */
export const PORTS: [string, number, number, string][] = [
  ['Shanghai', 122.0, 30.9, 'CHN'], ['Ningbo', 122.1, 29.9, 'CHN'], ['Shenzhen', 114.3, 22.3, 'CHN'], ['Qingdao', 120.4, 36.0, 'CHN'], ['Tianjin', 117.9, 38.9, 'CHN'],
  ['Busan', 129.1, 35.05, 'KOR'], ['Tokyo', 139.85, 35.45, 'JPN'], ['Kobe', 135.25, 34.6, 'JPN'], ['Kaohsiung', 120.25, 22.55, 'TWN'], ['Vladivostok', 131.9, 43.05, 'RUS'],
  ['Singapore', 103.8, 1.22, 'SGP'], ['Port Klang', 101.3, 2.95, 'MYS'], ['Jakarta', 106.9, -6.05, 'IDN'], ['Manila', 120.9, 14.55, 'PHL'], ['Ho Chi Minh City', 106.95, 10.45, 'VNM'],
  ['Laem Chabang', 100.85, 13.05, 'THA'], ['Chittagong', 91.75, 22.2, 'BGD'], ['Chennai', 80.35, 13.1, 'IND'], ['Mumbai', 72.85, 18.9, 'IND'], ['Colombo', 79.8, 6.95, 'LKA'],
  ['Karachi', 66.95, 24.75, 'PAK'], ['Jebel Ali', 55.0, 25.05, 'ARE'], ['Dammam', 50.25, 26.5, 'SAU'], ['Bandar Abbas', 56.25, 27.1, 'IRN'], ['Jeddah', 39.1, 21.45, 'SAU'],
  ['Salalah', 54.0, 16.9, 'OMN'], ['Djibouti', 43.1, 11.65, 'DJI'], ['Port Said', 32.35, 31.3, 'EGY'], ['Piraeus', 23.6, 37.9, 'GRC'], ['Istanbul', 28.95, 40.95, 'TUR'],
  ['Novorossiysk', 37.8, 44.65, 'RUS'], ['Odesa', 30.75, 46.45, 'UKR'], ['Constanța', 28.7, 44.15, 'ROU'], ['Genoa', 8.9, 44.35, 'ITA'], ['Marseille', 5.3, 43.3, 'FRA'],
  ['Barcelona', 2.2, 41.32, 'ESP'], ['Algeciras', -5.42, 36.12, 'ESP'], ['Tanger Med', -5.5, 35.88, 'MAR'], ['Lisbon', -9.2, 38.68, 'PRT'], ['Le Havre', 0.05, 49.48, 'FRA'],
  ['Rotterdam', 4.0, 51.95, 'NLD'], ['Antwerp', 4.3, 51.3, 'BEL'], ['Hamburg', 9.9, 53.55, 'DEU'], ['Felixstowe', 1.35, 51.93, 'GBR'], ['Gdańsk', 18.7, 54.42, 'POL'],
  ['St Petersburg', 30.2, 59.9, 'RUS'], ['Gothenburg', 11.85, 57.68, 'SWE'], ['New York', -74.05, 40.6, 'USA'], ['Savannah', -81.0, 32.05, 'USA'], ['Houston', -94.9, 29.5, 'USA'],
  ['Los Angeles', -118.25, 33.7, 'USA'], ['Oakland', -122.35, 37.8, 'USA'], ['Seattle', -122.4, 47.6, 'USA'], ['Vancouver', -123.2, 49.28, 'CAN'], ['Halifax', -63.55, 44.6, 'CAN'],
  ['Veracruz', -96.1, 19.2, 'MEX'], ['Manzanillo', -104.35, 19.05, 'MEX'], ['Colón', -79.9, 9.38, 'PAN'], ['Cartagena', -75.55, 10.38, 'COL'], ['Santos', -46.3, -24.0, 'BRA'],
  ['Rio de Janeiro', -43.15, -22.92, 'BRA'], ['Buenos Aires', -58.3, -34.6, 'ARG'], ['Valparaíso', -71.65, -33.0, 'CHL'], ['Callao', -77.2, -12.05, 'PER'], ['Lagos', 3.4, 6.4, 'NGA'],
  ['Abidjan', -4.0, 5.25, 'CIV'], ['Dakar', -17.45, 14.65, 'SEN'], ['Luanda', 13.25, -8.8, 'AGO'], ['Durban', 31.05, -29.9, 'ZAF'], ['Cape Town', 18.45, -33.88, 'ZAF'],
  ['Mombasa', 39.7, -4.08, 'KEN'], ['Dar es Salaam', 39.32, -6.82, 'TZA'], ['Sydney', 151.25, -33.97, 'AUS'], ['Melbourne', 144.9, -37.88, 'AUS'], ['Brisbane', 153.2, -27.35, 'AUS'],
  ['Fremantle', 115.72, -32.05, 'AUS'], ['Auckland', 174.8, -36.83, 'NZL'], ['Santo Domingo', -69.9, 18.45, 'DOM'], ['Kingston', -76.8, 17.95, 'JAM'], ['Chittagong Roads', 91.6, 21.9, 'BGD'],
];

/** Sea-lane graph: nodes in open water [id, lon, lat, chokepoint?] and the lanes between them. */
export const LANE_NODES: [string, number, number, string?][] = [
  // Atlantic and northern Europe
  ['nyc', -72.5, 39.6], ['sav', -79.5, 31.3], ['fla', -79.6, 25.6], ['gulf', -90, 25.5], ['hou', -94.6, 28.6], ['carib', -75, 15.5], ['windward', -73.6, 20.3],
  ['panC', -79.7, 9.9, 'panama'], ['panP', -79.5, 8.2, 'panama'], ['hal', -62, 43.5], ['natl', -45, 43], ['natl2', -25, 46], ['west_eu', -11, 48.5],
  ['channel', -1.5, 50.0], ['dover', 1.8, 51.1], ['northsea', 3.5, 53.8], ['skag', 9.5, 57.9], ['oresund', 12.7, 55.7, 'danish'], ['baltic', 17.5, 55.8],
  ['gfin', 26, 59.8], ['biscay', -10.5, 44.0], ['lisb', -10.3, 38.5], ['gib', -5.6, 35.95, 'gibraltar'], ['canary', -16, 28.5], ['dakar', -18.5, 14.3],
  ['eqatl', -25, 3], ['gog', 3.0, 3.5], ['luanda', 11.5, -9], ['cape', 18, -35.5], ['natalc', 33, -31], ['mozch', 41.5, -19], ['brazne', -33.5, -7],
  ['rio', -41.5, -24], ['plata', -55.5, -36], ['horn', -66, -57], ['chile', -73.5, -33], ['peru', -79, -12.5], ['ecu', -82, -2], ['mexP', -106, 18.5],
  ['lax', -119.5, 33.2], ['sfo', -124, 37.6], ['sea', -125.2, 48.3], ['npac1', -150, 45], ['npac2', -175, 46], ['npac3', 165, 42], ['jpE', 145, 36],
  ['hawaii', -158, 21], ['spac', -150, -15],
  // Mediterranean and Black Sea
  ['alboran', -2, 36.2], ['wmed', 3.5, 38.5], ['lig', 8.5, 43.2], ['tyrr', 12, 39.5], ['sicily', 12.5, 36.8], ['ionian', 19, 35.5], ['aegean', 25, 38.2],
  ['dard', 26.2, 40.1, 'bosporus'], ['bosp', 29.1, 41.2, 'bosporus'], ['blacksea', 32.5, 43.3], ['emed', 28.5, 34], ['psaid', 32.4, 31.6],
  // Red Sea, Gulf and Indian Ocean
  ['suez', 32.55, 29.8, 'suez'], ['redsea', 37.8, 21], ['bab', 43.4, 12.6, 'bab'], ['aden', 48, 12.3], ['arab', 60, 15], ['hormuz', 56.6, 26.4, 'hormuz'],
  ['pgulf', 51.5, 27.4], ['oman', 58.5, 23.5], ['kar', 66.5, 23.8], ['mum', 71.5, 18.5], ['lka', 80.5, 5.3], ['bengal', 87.5, 15], ['ctg', 91.2, 21],
  ['mal_n', 96.5, 6], ['malacca', 100.5, 2.8, 'malacca'], ['sgp', 104.2, 1.15], ['ind_c', 75, -5], ['ind_s', 80, -30], ['somali', 52, 3], ['mombasa', 41, -5],
  ['sunda', 105.8, -6.2, 'sunda'], ['java', 110, -5], ['timor', 122, -10], ['arafura', 135, -10], ['torres', 142.5, -10.3], ['coral', 154.5, -20],
  ['syd', 152.5, -34.3], ['bass', 146, -39.8], ['gab', 130, -37], ['perth', 113.5, -32.5], ['tasman', 165, -38], ['akl', 175, -36],
  // East Asia
  ['scs', 112, 10.5], ['gthai', 101.5, 11], ['vung', 107.5, 9.8], ['luzonW', 119.4, 14.5], ['hkg', 114.6, 21.6], ['taiwan', 119.6, 23.8], ['ecs', 124, 30.5],
  ['shai', 122.8, 31.1], ['yellow', 123.5, 36], ['bohai', 120.5, 38.6], ['korea', 129, 34.2], ['kii', 135.5, 33.3], ['tok', 140.2, 34.6], ['japansea', 133.5, 40],
];
export const LANES: [string, string][] = [
  ['nyc', 'natl'], ['natl', 'natl2'], ['natl2', 'west_eu'], ['west_eu', 'channel'], ['channel', 'dover'], ['dover', 'northsea'], ['northsea', 'skag'],
  ['skag', 'oresund'], ['oresund', 'baltic'], ['baltic', 'gfin'], ['west_eu', 'biscay'], ['biscay', 'lisb'], ['lisb', 'gib'], ['lisb', 'canary'],
  ['natl2', 'lisb'], ['hal', 'natl'], ['hal', 'nyc'], ['nyc', 'sav'], ['sav', 'fla'], ['fla', 'gulf'], ['gulf', 'hou'], ['fla', 'windward'], ['windward', 'carib'],
  ['carib', 'panC'], ['panC', 'panP'], ['panP', 'ecu'], ['panP', 'mexP'], ['mexP', 'lax'], ['lax', 'sfo'], ['sfo', 'sea'], ['ecu', 'peru'], ['peru', 'chile'],
  ['chile', 'horn'], ['horn', 'plata'], ['plata', 'rio'], ['rio', 'brazne'], ['brazne', 'eqatl'], ['eqatl', 'dakar'], ['dakar', 'canary'], ['canary', 'natl2'],
  ['carib', 'eqatl'], ['eqatl', 'gog'], ['gog', 'luanda'], ['luanda', 'cape'], ['rio', 'cape'], ['cape', 'natalc'], ['natalc', 'mozch'], ['mozch', 'mombasa'],
  ['mombasa', 'somali'], ['somali', 'aden'], ['natalc', 'ind_s'], ['ind_s', 'perth'], ['ind_s', 'ind_c'], ['ind_c', 'lka'], ['ind_c', 'sunda'],
  ['gib', 'alboran'], ['alboran', 'wmed'], ['wmed', 'lig'], ['wmed', 'tyrr'], ['wmed', 'sicily'], ['lig', 'tyrr'], ['tyrr', 'sicily'], ['sicily', 'ionian'],
  ['ionian', 'aegean'], ['ionian', 'emed'], ['aegean', 'emed'], ['aegean', 'dard'], ['dard', 'bosp'], ['bosp', 'blacksea'], ['emed', 'psaid'],
  ['psaid', 'suez'], ['suez', 'redsea'], ['redsea', 'bab'], ['bab', 'aden'], ['aden', 'arab'], ['arab', 'oman'], ['oman', 'hormuz'], ['hormuz', 'pgulf'],
  ['arab', 'kar'], ['arab', 'mum'], ['kar', 'mum'], ['mum', 'lka'], ['arab', 'lka'], ['lka', 'bengal'], ['bengal', 'ctg'], ['lka', 'mal_n'], ['bengal', 'mal_n'],
  ['mal_n', 'malacca'], ['malacca', 'sgp'], ['sgp', 'scs'], ['sgp', 'java'], ['sunda', 'java'], ['java', 'timor'], ['timor', 'arafura'], ['arafura', 'torres'],
  ['torres', 'coral'], ['coral', 'syd'], ['syd', 'bass'], ['bass', 'gab'], ['gab', 'perth'], ['syd', 'tasman'], ['tasman', 'akl'], ['coral', 'akl'],
  ['scs', 'gthai'], ['scs', 'vung'], ['scs', 'hkg'], ['scs', 'luzonW'], ['luzonW', 'hkg'], ['hkg', 'taiwan'], ['taiwan', 'ecs'], ['ecs', 'shai'], ['ecs', 'yellow'],
  ['yellow', 'bohai'], ['ecs', 'korea'], ['korea', 'japansea'], ['korea', 'kii'], ['kii', 'tok'], ['tok', 'jpE'], ['jpE', 'npac3'], ['npac3', 'npac2'],
  ['npac2', 'npac1'], ['npac1', 'sfo'], ['npac1', 'sea'], ['npac1', 'lax'], ['lax', 'hawaii'], ['hawaii', 'npac2'], ['hawaii', 'spac'], ['spac', 'akl'],
  ['spac', 'peru'], ['japansea', 'tok'],
];
