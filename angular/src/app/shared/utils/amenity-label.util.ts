import { LocalizationService } from '@abp/ng.core';

const AMENITY_LOCALIZATION_MAP: Record<string, string> = {
  // Hotel-level amenities (Manager:Amenity:*)
  infinitypool: '::Manager:Amenity:InfinityPool',
  spamassage: '::Manager:Amenity:SpaMassage',
  fitnessgym: '::Manager:Amenity:FitnessGym',
  restaurant: '::Manager:Amenity:Restaurant',
  airportshuttle: '::Manager:Amenity:AirportShuttle',
  rooftopbar: '::Manager:Amenity:RooftopBar',
  freeparking: '::Manager:Amenity:FreeParking',
  conferenceroom: '::Manager:Amenity:ConferenceRoom',
  frontdesk247: '::Manager:Amenity:FrontDesk247',
  expresslaundry: '::Manager:Amenity:ExpressLaundry',

  // Room-level amenities
  highspeedwifi: '::PublicDiscovery:Amenity:HighSpeedWifi',
  wifi: '::PublicDiscovery:Amenity:HighSpeedWifi',
  freewifi: '::Manager:RoomAmenity:FreeWifi',
  standingshower: '::Manager:RoomAmenity:StandingShower',
  seatingarea: '::Manager:RoomAmenity:SeatingArea',
  hotwater: '::Manager:RoomAmenity:HotWater',
  kitchenette: '::Manager:RoomAmenity:Kitchenette',
  privatepool: '::Manager:RoomAmenity:PrivatePool',
  balconyterrace: '::Manager:RoomAmenity:BalconyTerrace',
  separatediningarea: '::Manager:RoomAmenity:SeparateDiningArea',
  refrigerator: '::Manager:RoomAmenity:Refrigerator',
  smarttv55: '::Manager:RoomAmenity:SmartTv55',
  lakebalcony: '::Manager:RoomAmenity:LakeBalcony',
  electronicsafe: '::Manager:RoomAmenity:ElectronicSafe',
  jacuzzi: '::Manager:RoomAmenity:Jacuzzi',
  privatelivingroom: '::Manager:RoomAmenity:PrivateLivingRoom',
  minifridge: '::PublicDiscovery:Amenity:MiniFridge',
  workdesk: '::PublicDiscovery:Amenity:WorkDesk',
  desk: '::PublicDiscovery:Amenity:WorkDesk',
  airconditioner: '::PublicDiscovery:Amenity:AirConditioner',
  airconditioning: '::PublicDiscovery:Amenity:AirConditioner',
  ac: '::PublicDiscovery:Amenity:AirConditioner',
  bathtub: '::PublicDiscovery:Amenity:Bathtub',
  smarttv: '::PublicDiscovery:Amenity:SmartTv',
  flatscreentv: '::PublicDiscovery:Amenity:SmartTv',
  tv: '::PublicDiscovery:Amenity:SmartTv',
  balcony: '::PublicDiscovery:Amenity:Balcony',
  safebox: '::PublicDiscovery:Amenity:SafeBox',
  inroomsafe: '::PublicDiscovery:Amenity:SafeBox',
  minibar: '::PublicDiscovery:Amenity:Minibar',
  coffeemaker: '::PublicDiscovery:Amenity:CoffeeMaker',
  hairdryer: '::PublicDiscovery:Amenity:HairDryer',
  cityview: '::PublicDiscovery:Amenity:CityView',
  seaview: '::PublicDiscovery:Amenity:SeaView',
  oceanview: '::PublicDiscovery:Amenity:SeaView',
};

export function formatAmenityDisplayLabel(raw: string, localization: LocalizationService): string {
  if (!raw) return '';
  const compactKey = raw.replace(/[\s_-]+/g, '').toLowerCase();
  const locKey = AMENITY_LOCALIZATION_MAP[compactKey];
  if (locKey) {
    const translated = localization.instant(locKey);
    if (translated && translated !== locKey) {
      return translated;
    }
  }

  if (!raw.includes(' ')) {
    return raw
      .replace(/[_-]+/g, ' ')
      .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
      .replace(/([A-Z]+)([A-Z][a-z])/g, '$1 $2')
      .trim();
  }

  return raw.trim();
}
