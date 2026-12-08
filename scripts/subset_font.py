"""Rebuild the bundled numeric font from Google's OFL Lato-Bold.ttf.

Requires fonttools. Run once after downloading the upstream font into Fonts/.
The renamed subset retains only characters used by the rating badge.
"""
from pathlib import Path
from fontTools import subset
from fontTools.ttLib import TTFont

path = Path(__file__).resolve().parents[1] / 'src/PosterRatings/Fonts/Lato-Bold.ttf'
font = TTFont(path)
options = subset.Options()
options.name_IDs = ['*']
options.name_legacy = True
options.name_languages = ['*']
subsetter = subset.Subsetter(options=options)
subsetter.populate(text='0123456789. ')
subsetter.subset(font)
names = {1: 'Poster Ratings Digits', 2: 'Bold', 3: 'PosterRatingsDigits-Bold-1.0',
         4: 'Poster Ratings Digits Bold', 6: 'PosterRatingsDigits-Bold',
         16: 'Poster Ratings Digits', 17: 'Bold'}
for record in font['name'].names:
    if record.nameID in names:
        record.string = names[record.nameID].encode(record.getEncoding())
font.save(path)
print(f'Subset font: {path.stat().st_size} bytes')
