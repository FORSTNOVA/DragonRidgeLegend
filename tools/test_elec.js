try {
  const e = require('electron');
  console.log('electron type:', typeof e);
  console.log('keys:', Object.keys(e).slice(0, 10).join(', '));
} catch(err) {
  console.log('ERROR:', err.message);
}
