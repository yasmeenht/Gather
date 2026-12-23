// data.js
/* Lists and labels used by the partner pages. Listings, requests and subscriptions come from the server (hub-api.js). */
(() => {
    'use strict';
    const cities = ['Amman', 'Irbid', 'Aqaba', 'Madaba', 'Jerash', 'Salt', 'Wadi Musa (Petra)'];

    // One entry per provider type. "specifics" and "proof" drive the application steps.
    const types = {
        restaurant: { id: 'restaurant', name: 'Restaurant Owner', short: 'Restaurant', color: '#C43E22', color2: '#FFB199', art: 'picnic', hand: 'fill the table',
            blurb: 'Be the table a hungry group votes for.',
            perks: ['Menu and group dining offers', 'Featured as a “best match” for food plans', 'Inquiries straight from planning rooms'],
            specifics: [
                { key: 'cuisine', label: 'What do you serve?', multi: true, options: ['Levantine', 'Italian', 'Burgers', 'Seafood', 'Café & desserts', 'Grill'] },
                { key: 'dietary', label: 'Dietary options you can accommodate', multi: true, options: ['Vegetarian options', 'Vegan', 'Gluten-free', 'Allergy requests'] },
                { key: 'atmosphere', label: 'Atmosphere', multi: true, options: ['Quiet', 'Lively', 'Rooftop', 'Garden'] },
                { key: 'environment', label: 'Seating', multi: true, options: ['Indoor', 'Outdoor'] },
                { key: 'price', label: 'Price range', options: ['$ · under 8 JD', '$$ · 8–18 JD', '$$$ · 18 JD+'] }],
            proof: [{ key: 'registration', label: 'Commercial registration', document: true }, { key: 'permit', label: 'Health permit', document: true }] },
        activity: { id: 'activity', name: 'Activity Provider', short: 'Activity', color: '#3347FF', color2: '#8E9BFF', art: 'games', hand: 'make it a night',
            blurb: 'Help groups discover what they can do at your place.',
            perks: ['Activity details and flexible booking options', 'Group packages and offers', 'Participation requests from friend groups'],
            specifics: [
                { key: 'category', label: 'What kind of activity?', options: ['Padel', 'Football', 'Basketball', 'Tennis', 'Bowling', 'Escape rooms', 'Board games', 'Workshops', 'Hiking', 'Cycling', 'Climbing', 'Water activities', 'Music & entertainment'] },
                { key: 'environment', label: 'Setting', multi: true, options: ['Indoor', 'Outdoor'] },
                { key: 'intensity', label: 'Intensity', multi: true, options: ['Chill', 'Moderate', 'Intense'] },
                { key: 'groupSize', label: 'Biggest group you can host', options: ['Up to 6', '7–15', '16+'] }],
            proof: [{ key: 'license', label: 'Business license', document: true }, { key: 'insurance', label: 'Proof of insurance', document: true }] },
        guide: { id: 'guide', name: 'Tour Guide', arabic: 'مرشد سياحي', short: 'Tour guide', color: '#267A58', color2: '#9BE3C4', art: 'castle', hand: 'show them around',
            blurb: 'Help groups explore the places in their plan.',
            perks: ['Guiding services for a group’s chosen itinerary', 'Licensed-guide badge on every card', 'Trip requests with dates and languages'],
            specifics: [
                { key: 'languages', label: 'Languages you guide in', multi: true, options: ['Arabic', 'English', 'French', 'German', 'Spanish', 'Russian'] }],
            proof: [{ key: 'license', label: 'Tourism license', document: true }, { key: 'authority', label: 'Issuing authority', ph: 'e.g. Ministry of Tourism' }] },
        events: { id: 'events', name: 'Event Organizer', short: 'Event organizer', color: '#6656D6', color2: '#C9C2FF', art: 'friends', hand: 'make it a moment',
            blurb: 'Plan the birthdays and graduations groups dream up.',
            perks: ['Event packages and a portfolio gallery', 'Custom requests with budget and guest count', 'Quotations you build and send'],
            specifics: [
                { key: 'eventTypes', label: 'Events you plan', multi: true, options: ['Birthday', 'Graduation', 'Wedding', 'Engagement', 'Family gathering', 'Study session', 'Other celebration'] }],
            proof: [{ key: 'registration', label: 'Business registration', document: true }, { key: 'portfolio', label: 'Portfolio link', ph: 'instagram.com/yourstudio' }] }
    };

    window.HubData = { cities, types };
})();
