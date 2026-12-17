# Source PDF content map: book and non-book pages

Every PDF page of every mapped source PDF, as book content (a book and its print pages) or non-book content (front matter, back matter, and pages between book pages). One section per PDF, in CST Reader's tree order.

**Why.** [fsnow, 2026-12-05] "What I would like to do is map out all of the non-book content. For example, if the start page is 16, we will store the range 1 - 15 as non-book content. Similarly for a stretch at the end, where there is an index, etc. For more complex books there will be alternating ranges of book and non-book content. I want to map out and document all of these." And: "By mapping out all the book and non-book content, this also allows us to ensure that there are exactly as many PDF pages as we expect from the page markers."

**How the draft was made.** [observed] For each book, every print page from its first page marker to its last goes through `Source.PdfPageFor`, using the mapping for the hash of the PDF on SharePoint (`Source.ForVersion`). Missing pages are skipped. A PDF page no print page reaches is non-book. Hashes and page counts are SharePoint's as of 2026-12-03, from all 195 PDFs mapped then, downloaded that day (the 15 volume PDFs mapped on 2026-12-13 have the same hashes on SharePoint's listing of 2026-12-08); the full library listing is in a secret gist kept by the maintainer.

**Status.** Every section starts as *drafted from the page markers*: it shows where the mapping puts the book, not yet what the scan shows. A section becomes *confirmed* when the first and last page of each book run, and each non-book range, have been checked against the scan. A problem found in a PDF is recorded here and in [SOURCE_PDF_PAGINATION.md](SOURCE_PDF_PAGINATION.md) and [PDF_CLEANUP_AND_VERIFICATION.md](../features/in-progress/PDF_CLEANUP_AND_VERIFICATION.md) against the hash it was found in, and sent to the session that repairs the PDFs. [fsnow, 2026-12-05] "if we find any issues with the PDFs, we will note that for the current hashes but we will also notify egret-cst so that it can update the PDFs themselves"

[fsnow, 2026-12-05] "the 2010 PDFs, mostly marked dhammadownload.com, have some blank pages at the end, usually one or two". They are counted in the back matter.

A section applies to the hash it names. When SharePoint's copy changes (#1136), its section must be redone.

## Summary

[observed] 210 mapped PDFs; 197 with every print page placed and none past the end. The rest are listed with "see notes": a book whose page numbering starts over within one volume (#1205), a two-page scan (#1167), a book with no page markers (#1179), or a mapping that runs past the end of its PDF.

| books | PDF | PDF pages | book pages | non-book pages | |
|---|---|---|---|---|---|
| s0101m | 1957 edition/2 - Mula - Sutta/Sīlakkhandhavaggapāḷi.pdf | 267 | 236 | 31 |  |
| s0101m | 2010 edition/Mula/006-Sīlakkhandhavaggapāḷi.pdf | 270 | 236 | 34 |  |
| s0102m | 1957 edition/2 - Mula - Sutta/Mahāvaggapāḷi.pdf | 311 | 283 | 28 |  |
| s0102m | 2010 edition/Mula/007-Mahāvaggapāḷi.pdf | 314 | 283 | 31 |  |
| s0103m | 1957 edition/2 - Mula - Sutta/Pāthikavaggapāḷi.pdf | 299 | 260 | 39 |  |
| s0103m | 2010 edition/Mula/008-Pāthikavaggapāḷi.pdf | 302 | 260 | 42 |  |
| s0201m | 1957 edition/2 - Mula - Sutta/Mūlapaṇṇāsapāḷi.pdf | 451 | 415 | 36 |  |
| s0201m | 2010 edition/Mula/009-Mūlapaṇṇāsapāḷi (only pp1-197).pdf | 215 | 197 | 18 | see notes |
| s0202m | 1957 edition/2 - Mula - Sutta/Majjhimapaṇṇāsapāḷi.pdf | 476 | 439 | 37 |  |
| s0202m | 2010 edition/Mula/010-Majjhimapaṇṇāsapāḷi.pdf | 482 | 439 | 43 |  |
| s0203m | 1957 edition/2 - Mula - Sutta/Uparipaṇṇāsapāḷi.pdf | 383 | 352 | 31 |  |
| s0203m | 2010 edition/Mula/011-Uparipaṇṇāsapāḷi.pdf | 386 | 352 | 34 |  |
| s0301m, s0302m | 1957 edition/2 - Mula - Sutta/Sagāthāvagga-Nidānavaggasaṃyuttapāḷi.pdf | 285 | 248 | 37 | see notes |
| s0301m, s0302m | 2010 edition/Mula/012-Sagāthāvagga-Nidānavaggasaṃyuttapāḷi.pdf | 558 | 472 | 86 |  |
| s0303m, s0304m | 1957 edition/2 - Mula - Sutta/Khandhavagga-Saḷāyatanavaggasaṃyuttapāḷi.pdf | 608 | 567 | 41 |  |
| s0303m, s0304m | 2010 edition/Mula/013-Khandhavagga-Saḷāyatanavaggasaṃyuttapāḷi.pdf | 614 | 567 | 47 |  |
| s0305m | 1957 edition/2 - Mula - Sutta/Mahāvaggasaṃyuttapāḷi.pdf | 457 | 415 | 42 |  |
| s0305m | 2010 edition/Mula/014-Mahāvaggasaṃyuttapāḷi.pdf | 462 | 415 | 47 |  |
| s0401m, s0402m1, s0402m2, s0402m3 | 1957 edition/2 - Mula - Sutta/Ekaka-Duka-Tika-Catukkanipātapāḷi.pdf | 654 | 579 | 75 |  |
| s0401m, s0402m1, s0402m2, s0402m3 | 2010 edition/Mula/015-Ekaka-Duka-Tika-Catukkanipātapāḷi.pdf | 658 | 579 | 79 |  |
| s0403m1, s0403m2, s0403m3 | 1957 edition/2 - Mula - Sutta/Pañcaka-Chakka-Sattakanipātapāḷi.pdf | 571 | 512 | 59 |  |
| s0403m1, s0403m2, s0403m3 | 2010 edition/Mula/016-Pañcaka-Chakka-Sattaka-nipātapāḷi.pdf | 578 | 512 | 66 |  |
| s0404m1, s0404m2, s0404m3, s0404m4 | 1957 edition/2 - Mula - Sutta/Aṭṭhaka-Navaka-Dasaka-Ekādasakanipātapāḷi.pdf | 611 | 557 | 54 |  |
| s0404m1, s0404m2, s0404m3, s0404m4 | 2010 edition/Mula/017-Aṭṭhaka-Navaka-Dasaka-Ekādasakanipātapāḷi.pdf | 618 | 557 | 61 |  |
| s0501m, s0502m, s0503m, s0504m, s0505m | 1957 edition/2 - Mula - Sutta/Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi.pdf | 554 | 452 | 102 |  |
| s0501m, s0502m, s0503m, s0504m, s0505m | 2010 edition/Mula/019-Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi.pdf | 562 | 452 | 110 |  |
| s0506m, s0507m, s0508m, s0509m | 1957 edition/2 - Mula - Sutta/Vimānavatthu-Petavatthu-Theragāthā-Therīgāthāpāḷi.pdf | 544 | 433 | 111 |  |
| s0506m, s0507m, s0508m, s0509m | 2010 edition/Mula/020-Vimānavatthu-PetavatthuTheragāthā-Therīgāthāpāḷi.pdf | 554 | 433 | 121 |  |
| s0510m1 | 1957 edition/2 - Mula - Sutta/Apadānapāḷi–1.pdf | 551 | 445 | 106 |  |
| s0510m1 | 2010 edition/Mula/021-Apadānapāḷi - 1.pdf | 520 | 445 | 75 |  |
| s0510m2, s0511m, s0512m | 1957 edition/2 - Mula - Sutta/Apadānapāḷi–2- Buddhavaṃsa- Cariyāpiṭakapāḷi.pdf | 490 | 420 | 70 |  |
| s0510m2, s0511m, s0512m | 2010 edition/Mula/022-Apadānapāḷi – 2 Buddhavaṃsa- Cariyāpiṭakapāḷi (2010).pdf | 494 | 420 | 74 |  |
| s0513m | 1957 edition/2 - Mula - Sutta/Jātakapāḷi-1.pdf | 518 | 400 | 118 |  |
| s0513m | 2010 edition/Mula/023-Jātakapāḷi-1.pdf | 510 | 400 | 110 |  |
| s0514m | 1957 edition/2 - Mula - Sutta/Jātakapāḷi-2.pdf | 495 | 378 | 117 |  |
| s0514m | 2010 edition/Mula/024-Jātakapāḷi-2.pdf | 498 | 378 | 120 |  |
| s0515m | 1957 edition/2 - Mula - Sutta/Mahāniddesapāḷi.pdf | 486 | 410 | 76 |  |
| s0515m | 2010 edition/Mula/025-Mahāniddesapāḷi.pdf | 490 | 410 | 80 |  |
| s0516m | 1957 edition/2 - Mula - Sutta/Cūḷaniddesapāḷi.pdf | 347 | 307 | 40 |  |
| s0516m | 2010 edition/Mula/026-Cūḷaniddesapāḷi.pdf | 350 | 307 | 43 |  |
| s0517m | 1957 edition/2 - Mula - Sutta/Paṭisambhidāmaggapāḷi.pdf | 448 | 419 | 29 |  |
| s0517m | 2010 edition/Mula/018-Paṭisambhidāmaggapāḷi.pdf | 460 | 419 | 41 |  |
| s0519m, s0520m | 1957 edition/2 - Mula - Sutta/Netti-Peṭakopadesapāḷi.pdf | 388 | 341 | 47 |  |
| s0519m, s0520m | 2010 edition/Mula/027-Netti-Peṭakopadesapāḷi.pdf | 394 | 341 | 53 |  |
| s0518m | 1957 edition/2 - Mula - Sutta/Milindapañhapāḷi.pdf | 458 | 408 | 50 |  |
| s0518m | 2010 edition/Mula/028-Milindapañhapāḷi.pdf | 462 | 408 | 54 |  |
| vin01m | 1957 edition/1 - Mula - Vinaya/Pārājikapāḷi.pdf | 427 | 381 | 46 |  |
| vin01m | 2010 edition/Mula/001-Pārājikapāḷi.pdf | 432 | 381 | 51 |  |
| vin02m1 | 1957 edition/1 - Mula - Vinaya/Pācittiyapāḷi.pdf | 505 | 470 | 35 |  |
| vin02m1 | 2010 edition/Mula/002-Pācittiyapāḷi.pdf | 516 | 470 | 46 |  |
| vin02m2 | 1957 edition/1 - Mula - Vinaya/Mahāvaggapāḷi.pdf | 563 | 511 | 52 |  |
| vin02m2 | 2010 edition/Mula/003-Mahāvaggapāḷi.pdf | 678 | 511 | 167 |  |
| vin02m3 | 1957 edition/1 - Mula - Vinaya/Cūḷavaggapāḷi.pdf | 554 | 508 | 46 |  |
| vin02m3 | 2010 edition/Mula/004-Cūḷavaggapāḷi.pdf | 558 | 508 | 50 |  |
| vin02m4 | 1957 edition/1 - Mula - Vinaya/Parivārapāḷi.pdf | 413 | 390 | 23 |  |
| vin02m4 | 2010 edition/Mula/005-Parivārapāḷi.pdf | 446 | 390 | 56 |  |
| abh01m | 1957 edition/3 - Mula - Abhidhamma/Dhammasaṅgaṇīpāḷi.pdf | 326 | 298 | 28 |  |
| abh01m | 2010 edition/Mula/029-Dhammasaṅgaṇīpāḷi.pdf | 330 | 298 | 32 |  |
| abh02m | 1957 edition/3 - Mula - Abhidhamma/Vibhaṅgapāḷi.pdf | 476 | 453 | 23 |  |
| abh02m | 2010 edition/Mula/030-Vibhaṅgapāḷi.pdf | 482 | 453 | 29 |  |
| abh03m1, abh03m2 | 1957 edition/3 - Mula - Abhidhamma/Dhātukathā-Puggalapaññattipāḷi.pdf | 205 | 185 | 20 |  |
| abh03m1, abh03m2 | 2010 edition/Mula/031-Dhātukathā-Puggalapaññattipāḷi.pdf | 210 | 185 | 25 |  |
| abh03m3 | 1957 edition/3 - Mula - Abhidhamma/Kathāvatthupāḷi.pdf | 495 | 454 | 41 |  |
| abh03m3 | 2010 edition/Mula/032-Kathāvatthupāḷi.pdf | 498 | 454 | 44 |  |
| abh03m4 | 1957 edition/3 - Mula - Abhidhamma/Yamakapāḷi-1.pdf | 282 | 265 | 17 |  |
| abh03m4 | 2010 edition/Mula/033-Yamakapāḷi-1.pdf | 290 | 265 | 25 |  |
| abh03m5 | 1957 edition/3 - Mula - Abhidhamma/Yamakapāḷi-2.pdf | 335 | 316 | 19 |  |
| abh03m5 | 2010 edition/Mula/034-Yamakapāḷi-2.pdf | 338 | 316 | 22 |  |
| abh03m6 | 1957 edition/3 - Mula - Abhidhamma/Yamakapāḷi-3.pdf | 348 | 330 | 18 |  |
| abh03m6 | 2010 edition/Mula/035-Yamakapāḷi-3.pdf | 350 | 330 | 20 |  |
| abh03m7 | 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-1.pdf | 498 | 464 | 34 |  |
| abh03m7 | 2010 edition/Mula/036-Paṭṭhānapāḷi-1.pdf | 502 | 464 | 38 |  |
| abh03m8 | 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-2.pdf | 531 | 493 | 38 |  |
| abh03m8 | 2010 edition/Mula/037-Paṭṭhānapāḷi-2.pdf | 535 | 493 | 42 |  |
| abh03m9 | 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-3.pdf | 621 | 605 | 16 |  |
| abh03m9 | 2010 edition/Mula/038-Paṭṭhānapāḷi-3.pdf | 628 | 605 | 23 |  |
| abh03m10 | 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-4.pdf | 651 | 636 | 15 |  |
| abh03m10 | 2010 edition/Mula/039-Paṭṭhānapāḷi-4.pdf | 652 | 636 | 16 |  |
| abh03m11 | 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-5.pdf | 893 | 442 | 451 |  |
| abh03m11 | 2010 edition/Mula/040-Paṭṭhānapāḷi-5.pdf | 458 | 442 | 16 |  |
| s0101a | 1957 edition/4 - Atthakatha/Sīlakkhandhavagga-aṭṭhakathā.pdf | 417 | 338 | 79 |  |
| s0102a | 1957 edition/4 - Atthakatha/Mahāvagga-aṭṭhakathā.pdf | 443 | 403 | 40 |  |
| s0103a | 1957 edition/4 - Atthakatha/Pāthikavagga-aṭṭhakathā.pdf | 295 | 251 | 44 |  |
| s0201a | 1957 edition/4 - Atthakatha/Mūlapaṇṇāsa-aṭṭhakathā -1.pdf | 446 | 398 | 48 | |
| s0201a | 1957 edition/4 - Atthakatha/Mūlapaṇṇāsa-aṭṭhakathā -2.pdf | 382 | 320 | 62 |  |
| s0202a | 1957 edition/4 - Atthakatha/Majjhimapaṇṇāsa-aṭṭhakathā.pdf | 376 | 309 | 67 |  |
| s0203a | 1957 edition/4 - Atthakatha/Uparipaṇṇāsa-aṭṭhakathā.pdf | 293 | 254 | 39 |  |
| s0301a | 1957 edition/4 - Atthakatha/Sagāthāvagga-aṭṭhakathā.pdf | 398 | 325 | 73 |  |
| s0302a, s0303a | 1957 edition/4 - Atthakatha/Nidānavagga-Khandhavagga-aṭṭhakathā.pdf | 389 | 323 | 66 |  |
| s0304a, s0305a | 1957 edition/4 - Atthakatha/Saḷāyatanavagga-Mahāvagga-aṭṭhakathā.pdf | 421 | 341 | 80 |  |
| s0401a | 1957 edition/4 - Atthakatha/Ekakanipāta-aṭṭhakathā.pdf | 484 | 416 | 68 |  |
| s0402a | 1957 edition/4 - Atthakatha/Duka-tika-catukkanipāta-aṭṭhakathā.pdf | 511 | 397 | 114 |  |
| s0403a, s0404a | 1957 edition/4 - Atthakatha/Pañcakanipātādi-aṭṭhakathā.pdf | 392 | 356 | 36 |  |
| s0501a | 1957 edition/4 - Atthakatha/Khuddakapāṭha-aṭṭhakathā.pdf | 266 | 216 | 50 |  |
| s0502a | 1957 edition/4 - Atthakatha/Dhammapada-aṭṭhakathā-1.pdf | 500 | 447 | 53 | |
| s0502a | 1957 edition/4 - Atthakatha/Dhammapada-aṭṭhakathā-2.pdf | 527 | 456 | 71 |  |
| s0503a | 1957 edition/4 - Atthakatha/Udāna-aṭṭhakathā.pdf | 474 | 393 | 81 |  |
| s0504a | 1957 edition/4 - Atthakatha/Itivuttaka-aṭṭhakathā.pdf | 435 | 355 | 80 |  |
| s0505a | 1957 edition/4 - Atthakatha/Suttanipāta-aṭṭhakathā - 1.pdf | 388 | 314 | 74 | |
| s0505a | 1957 edition/4 - Atthakatha/Suttanipāta-aṭṭhakathā - 2.pdf | 421 | 324 | 97 |  |
| s0506a | 1957 edition/4 - Atthakatha/Vimānavatthu-aṭṭhakathā.pdf | 430 | 335 | 95 |  |
| s0507a | 1957 edition/4 - Atthakatha/Petavatthu-aṭṭhakathā.pdf | 361 | 270 | 91 |  |
| s0508a1 | 1957 edition/4 - Atthakatha/Theragāthā-aṭṭhakathā-1.pdf | 643 | 485 | 158 |  |
| s0508a2 | 1957 edition/4 - Atthakatha/Theragāthā-aṭṭhakathā-2.pdf | 688 | 546 | 142 |  |
| s0509a | 1957 edition/4 - Atthakatha/Therīgāthā-aṭṭhakathā.pdf | 395 | 305 | 90 |  |
| s0510a | 1957 edition/4 - Atthakatha/Apadāna-aṭṭhakathā-1.pdf | 442 | 352 | 90 | |
| s0510a | 1957 edition/4 - Atthakatha/Apadāna-aṭṭhakathā-2.pdf | 371 | 303 | 68 |  |
| s0511a | 1957 edition/4 - Atthakatha/Buddhavaṃsa-aṭṭhakathā.pdf | 451 | 354 | 97 |  |
| s0512a | 1957 edition/4 - Atthakatha/Cariyāpiṭaka-aṭṭhakathā.pdf | 384 | 328 | 56 |  |
| s0513a1 | 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-1.pdf | 628 | 538 | 90 |  |
| s0513a2 | 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-2.pdf | 487 | 408 | 79 |  |
| s0513a3 | 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-3.pdf | 623 | 517 | 106 |  |
| s0513a4 | 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-4.pdf | 615 | 504 | 111 | |
| s0513a4, s0514a1 | 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-5.pdf | 679 | 551 | 128 |  |
| s0514a2 | 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-6.pdf | 340 | 332 | 8 |  |
| s0514a3 | 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-7.pdf | 498 | 387 | 111 |  |
| s0515a | 1957 edition/4 - Atthakatha/Mahāniddesa-aṭṭhakathā.pdf | 539 | 419 | 120 |  |
| s0516a, s0519a | 1957 edition/4 - Atthakatha/Cūḷaniddesa-aṭṭhakathā Netti-aṭṭhakathā.pdf | 515 | 416 | 99 |  |
| s0517a | 1957 edition/4 - Atthakatha/Paṭisambhidāmagga-aṭṭhakathā-1.pdf | 406 | 345 | 61 | |
| s0517a | 1957 edition/4 - Atthakatha/Paṭisambhidāmagga-aṭṭhakathā-2.pdf | 396 | 321 | 75 |  |
| vin01a | 1957 edition/4 - Atthakatha/Pārājikakaṇḍa-aṭṭhakathā-1.pdf | 401 | 345 | 56 | |
| vin01a | 1957 edition/4 - Atthakatha/Pārājikakaṇḍa-aṭṭhakathā-2.pdf | 350 | 312 | 38 |  |
| vin02a1, vin02a2 | 1957 edition/4 - Atthakatha/Pācityādi-aṭṭhakathā.pdf | 490 | 436 | 54 |  |
| vin02a3, vin02a4 | 1957 edition/4 - Atthakatha/Cūḷavaggādi-aṭṭhakathā.pdf | 304 | 265 | 39 |  |
| abh01a | 1957 edition/4 - Atthakatha/Dhammasaṅgaṇī-aṭṭhakathā.pdf | 513 | 454 | 59 |  |
| abh02a | 1957 edition/4 - Atthakatha/Vibhaṅga-aṭṭhakathā.pdf | 531 | 508 | 23 |  |
| abh03a | 1957 edition/4 - Atthakatha/Pañcappakaraṇa-aṭṭhakathā.pdf | 538 | 499 | 39 |  |
| s0101t | 1957 edition/5 - Tika_/Sīlakkhandhavagga-ṭīkā.pdf | 445 | 405 | 40 |  |
| s0102t | 1957 edition/5 - Tika_/Mahāvagga-ṭīkā.pdf | 396 | 358 | 38 |  |
| s0103t | 1957 edition/5 - Tika_/Pāthikavagga-ṭīkā.pdf | 321 | 292 | 29 |  |
| s0104t | 1957 edition/5 - Tika_/Sīlakkhandhavagga-abhinavaṭīkā-1.pdf | 528 | 500 | 28 |  |
| s0105t | 1957 edition/5 - Tika_/Sīlakkhandhavagga-abhinavaṭīkā-2.pdf | 470 | 437 | 33 |  |
| s0201t | 1957 edition/5 - Tika_/Mūlapaṇṇāsa-ṭīkā-1.pdf | 428 | 394 | 34 | |
| s0201t | 1957 edition/5 - Tika_/Mūlapaṇṇāsa-ṭīkā-2.pdf | 354 | 324 | 30 |  |
| s0202t, s0203t | 1957 edition/5 - Tika_/Majjhimapaṇṇāsa-Uparipaṇṇāsa-ṭīkā.pdf | 471 | 441 | 30 |  |
| s0301t | 1957 edition/5 - Tika_/Saṃyuttaṭīkā -1.pdf | 393 | 345 | 48 |  |
| s0302t, s0303t, s0304t, s0305t | 1957 edition/5 - Tika_/Saṃyuttaṭīkā -2.pdf | 617 | 549 | 68 |  |
| s0401t | 1957 edition/5 - Tika_/Ekakanipāta-ṭīkā.pdf | 320 | 288 | 32 |  |
| s0402t | 1957 edition/5 - Tika_/Duka-tika-catukkanipāta-ṭīkā.pdf | 437 | 396 | 41 |  |
| s0403t, s0404t | 1957 edition/5 - Tika_/Pañcakanipātādi-ṭīkā.pdf | 409 | 371 | 38 |  |
| s0519t, s0501t | 1957 edition/5 - Tika_/Nettiṭīkā - Nettivibhāvinī.pdf | 533 | 507 | 26 |  |
| vin01t1 | 1957 edition/5 - Tika_/Sāratthadīpanī-ṭīkā-1.pdf | 520 | 460 | 60 |  |
| vin01t2 | 1957 edition/5 - Tika_/Sāratthadīpanī-ṭīkā-2.pdf | 510 | 448 | 62 |  |
| vin02t | 1957 edition/5 - Tika_/Sāratthadīpanī-ṭīkā-3.pdf | 565 | 496 | 69 |  |
| vin04t | 1957 edition/5 - Tika_/Dvematika_Bhikkhupatimokkha_Bhikkhunipatimokkhapatha.pdf | 160 | 131 | 29 | wrong PDF: vin04t's source is Kaṅkhāvitaraṇī-aṭṭhakathā.pdf; see notes |
| vin05t | 1957 edition/5 - Tika_/Vinayasaṅgahaṭṭhakathā.pdf | 474 | 468 | 6 |  |
| vin06t | 1957 edition/5 - Tika_/Vajirabuddhi-ṭīkā.pdf | 652 | 585 | 67 |  |
| vin07t | 1957 edition/5 - Tika_/Vimativinodanī-ṭīkā-1.pdf | 405 | 362 | 43 | |
| vin07t | 1957 edition/5 - Tika_/Vimativinodanī-ṭīkā-2.pdf | 361 | 319 | 42 |  |
| vin08t | 1957 edition/5 - Tika_/Vinayalankara Tika Part - 1.pdf | 220 | 217 | 3 | see notes |
| vin08t | 1957 edition/5 - Tika_/Vinayalankara Tika - 2.pdf | 229 |  |  | see notes |
| vin09t | 1957 edition/5 - Tika_/Kaṅkhāvitaraṇī purāṇa-abhinava-ṭīkā.pdf | 526 | 489 | 37 |  |
| vin10t | 1957 edition/5 - Tika_/Vinayavinicchayo-uttaravinicchayo.pdf | 416 | 395 | 21 |  |
| vin11t | 1957 edition/5 - Tika_/Vinayavinicchaya Tika Part 1.pdf | 612 | 571 | 41 | |
| vin11t | 1957 edition/5 - Tika_/Vinayavinicchaya Tika Part 2.pdf | 562 | 530 | 32 |  |
| vin12t | 1957 edition/5 - Tika_/Pacityadiyojanapali-1-2.pdf | 394 | 383 | 11 | see notes |
| vin13t | 1957 edition/5 - Tika_/Khuddasikkhā-mūlasikkhā.pdf | 535 | 498 | 37 |  |
| abh01t, abh04t | 1957 edition/5 - Tika_/Dhammasaṅgaṇī-mūlaṭīkā-anuṭīkā.pdf | 465 | 423 | 42 |  |
| abh02t | 1957 edition/5 - Tika_/Vibhaṅga-mūlaṭīkā-anuṭīkā.pdf | 505 | 235 | 270 | see notes |
| abh03t, abh05t | 1957 edition/5 - Tika_/Pañcappakaraṇa-mūlaṭīkā-anuṭīkā.pdf | 621 | 571 | 50 |  |
| abh06t | 1957 edition/5 - Tika_/Abhidhammavatara etc..pdf | 250 | 186 | 64 | see notes |
| abh07t | 1957 edition/5 - Tika_/Tika-Abhidhammatthasangaho.pdf | 163 | 153 | 10 | see notes |
| abh08t | 1957 edition/5 - Tika_/Abhidhammāvatāra purāṇa-abhinava-ṭīkā-1.pdf | 396 | 360 | 36 | |
| abh08t | 1957 edition/5 - Tika_/Abhidhammavatara Abhinava Tika-2.pdf | 410 | 378 | 32 |  |
| abh09t | 1957 edition/5 - Tika_/Mohavicchedanī (abhidhammamātikā).pdf | 520 | 95 | 425 | see notes |
| e0101n | Anya/1. Visuddhimagga/1. Visuddhimagga-1.pdf | 412 | 370 | 42 |  |
| e0102n | Anya/1. Visuddhimagga/2. Visuddhimagga-2.pdf | 395 | 356 | 39 |  |
| e0103n | Anya/1. Visuddhimagga/3. Visuddhimagga-Mahāṭīkā-1.pdf | 526 | 461 | 65 |  |
| e0104n | Anya/1. Visuddhimagga/4. Visuddhimagga-Mahāṭīkā-2.pdf | 569 | 535 | 34 |  |
| e0105n | Anya/1. Visuddhimagga/5. Visuddhimagga-Nidānakathā.pdf | 81 | 73 | 8 |  |
| e0901n | Anya/2. Saṅgāyana-puccha vissajjanā/1. Dīghanikāya (Pu-Vi).pdf | 257 | 239 | 18 |  |
| e0902n | Anya/2. Saṅgāyana-puccha vissajjanā/2. Majjhimanikāya (Pu-Vi)_Vol 1.pdf | 241 | 228 | 13 | |
| e0902n | Anya/2. Saṅgāyana-puccha vissajjanā/2. Majjhimanikāya (Pu-Vi)_Vol 2.pdf | 275 | 259 | 16 |  |
| e0903n | Anya/2. Saṅgāyana-puccha vissajjanā/3. Saṃyuttanikāya (Pu-Vi)_Vol 1.pdf | 287 | 271 | 16 | |
| e0903n | Anya/2. Saṅgāyana-puccha vissajjanā/3. Saṃyuttanikāya (Pu-Vi)_Vol 2.pdf | 342 | 317 | 25 |  |
| e0904n | Anya/2. Saṅgāyana-puccha vissajjanā/4. Aṅguttaranikāya (Pu-Vi)_Vol 1.pdf | 383 | 362 | 21 | |
| e0904n | Anya/2. Saṅgāyana-puccha vissajjanā/4. Aṅguttaranikāya (Pu-Vi)_Vol 2.pdf | 283 | 271 | 12 |  |
| e0905n | Anya/2. Saṅgāyana-puccha vissajjanā/5. Vinayapiṭaka (Pu-Vi)_Vol 1.pdf | 257 | 240 | 17 | |
| e0905n | Anya/2. Saṅgāyana-puccha vissajjanā/5. Vinayapiṭaka (Pu-Vi)_Vol 2.pdf | 303 | 282 | 21 |  |
| e0906n | Anya/2. Saṅgāyana-puccha vissajjanā/6. Abhidhammapiṭaka (Pu-Vi).pdf | 178 | 167 | 11 |  |
| e0201n | Anya/3. Leḍī sayāḍo gantha-saṅgaho/1. Niruttidīpanī.pdf | 877 | 563 | 314 |  |
| e0401n | Anya/3. Leḍī sayāḍo gantha-saṅgaho/3. Anudīpanīpāṭha.pdf | 332 | 324 | 8 |  |
| e0501n | Anya/3. Leḍī sayāḍo gantha-saṅgaho/4. Paṭṭhānuddesa dīpanīpāṭha_printed.pdf | 635 | 0 | 635 | see notes |
| e0601n | Anya/4. Buddha-vandanā gantha-saṅgaho/1. Namakkāraṭīkā.pdf | 240 | 226 | 14 |  |
| e0602n | Anya/4. Buddha-vandanā gantha-saṅgaho/2. Mahāpaṇāmapāṭha.pdf | 222 | 174 | 48 |  |
| e0702n | Anya/5. Vaṃsa-gantha-saṅgaho/3. Sāsanavaṃsappadīpikā.pdf | 204 | 187 | 17 |  |
| e0703n | Anya/5. Vaṃsa-gantha-saṅgaho/2. Mahāvaṃsa (Vol-1).pdf | 399 | 392 | 7 |  |
| e0704n | Anya/5. Vaṃsa-gantha-saṅgaho/4. Chakesadhātuvaṃsa.pdf | 116 | 19 | 97 |  |
| e0801n | Anya/6. Byākaraṇa gantha-saṅgaho/2. Moggallānabyākaraṇaṃ.pdf | 309 | 292 | 17 |  |
| e0802n | Anya/6. Byākaraṇa gantha-saṅgaho/1. Kaccāyanabyākaraṇaṃ_1990.pdf | 421 | 315 | 106 |  |
| e0803n | Anya/6. Byākaraṇa gantha-saṅgaho/3. Saddanītippakaraṇaṃ (padamālā).pdf | 473 | 418 | 55 |  |
| e0804n | Anya/6. Byākaraṇa gantha-saṅgaho/4. Saddanītippakaraṇaṃ (dhātumālā).pdf | 472 | 391 | 81 |  |
| e0805n | Anya/6. Byākaraṇa gantha-saṅgaho/6. Padarūpasiddhi.pdf | 575 | 422 | 153 |  |
| e0806n | Anya/6. Byākaraṇa gantha-saṅgaho/7. Moggallānapañcikā.pdf | 292 | 286 | 6 |  |
| e0807n | Anya/6. Byākaraṇa gantha-saṅgaho/8. Payogasiddhipāṭha.pdf | 322 | 304 | 18 |  |
| e0808n, e0809n, e0811n | Anya/6. Byākaraṇa gantha-saṅgaho/9. Vuttodaya 10. Abhidhānappadīpikāpātha 12. Subodhālaṅkāro.pdf | 263 | 144 | 119 |  |
| e0810n | Anya/6. Byākaraṇa gantha-saṅgaho/11. Abhidhānappadīpikāṭīkā.pdf | 763 | 621 | 142 |  |
| e0813n | Anya/6. Byākaraṇa gantha-saṅgaho/14b. Bālāvatāra gaṇṭhipadatthavinicchayasāra (Vol-2).pdf | 559 | 395 | 164 | Volume 2; volume 1 is 14a (Vol-1).pdf |
| e1001n | Anya/7. Nīti-gantha-saṅgaho/6. Kavidappaṇanīti.pdf | 278 | 229 | 49 |  |
| e1003n | Anya/7. Nīti-gantha-saṅgaho/5. Dhammanīti.pdf | 152 | 147 | 5 |  |
| e1004n | Anya/7. Nīti-gantha-saṅgaho/4. Mahārahanīti.pdf | 120 | 112 | 8 |  |
| e1007n | Anya/7. Nīti-gantha-saṅgaho/3. Sūrassatinīti.pdf | 210 | 196 | 14 | see notes |
| e1008n | Anya/7. Nīti-gantha-saṅgaho/10. Cāṇakyanīti.pdf | 87 | 80 | 7 |  |
| e1009n | Anya/7. Nīti-gantha-saṅgaho/8. Naradakkhadīpanī.pdf | 607 | 591 | 16 |  |
| e1010n | Anya/7. Nīti-gantha-saṅgaho/9. Caturārakkhadīpanī and Kāyapaccavekkhana.pdf | 381 | 353 | 28 |  |
| e1101n | Anya/8. Pakiṇṇaka-gantha-saṅgaho/1. Rasavāhinī.pdf | 190 | 173 | 17 |  |
| e1103n | Anya/8. Pakiṇṇaka-gantha-saṅgaho/3. Vessantaragīti.pdf | 226 | 216 | 10 |  |
| e1201n | Anya/9. Sihaḷa-gantha-saṅgaho/1. Moggallāna vuttivivaraṇapañcikā (with Moggallānabyākaraṇaṃ).pdf | 531 | 380 | 151 |  |
| e1203n, e1205n | Anya/9. Sihaḷa-gantha-saṅgaho/3. and 5. Dāṭhāvaṃsa_Dhātuvaṃsa.pdf | 286 | 183 | 103 |  |
| e1209n | Anya/9. Sihaḷa-gantha-saṅgaho/9. Telakaṭāhagāthā Pali Burmese English.pdf | 149 | 32 | 117 |  |
| e0814n | Anya/6. Byākaraṇa gantha-saṅgaho/5. Saddanītippakaraṇaṃ (suttamālā).pdf | 492 | 0 | 492 | see notes |

## PDFs


### 1957 edition/2 - Mula - Sutta/Sīlakkhandhavaggapāḷi.pdf

267 PDF pages · hash `bRyqCyHzdhV9y8T+QN4yxW+yTd4=` · books: s0101m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–254 | s0101m print 1–236 |
| 255–267 | non-book: back matter |

### 2010 edition/Mula/006-Sīlakkhandhavaggapāḷi.pdf

270 PDF pages · hash `JAxSkbdllHxV0QvVFdTbD95gBQk=` · books: s0101m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–22 | non-book: front matter |
| 23–258 | s0101m print 1–236 |
| 259–270 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Mahāvaggapāḷi.pdf

311 PDF pages · hash `n+/C6hMH4KUB7Vv2MOWNuEbR73U=` · books: s0102m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–292 | s0102m print 1–283 |
| 293–311 | non-book: back matter |

### 2010 edition/Mula/007-Mahāvaggapāḷi.pdf

314 PDF pages · hash `IoIDy/nUepwdKg4jBEmYdPSJobU=` · books: s0102m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–295 | s0102m print 1–283 |
| 296–314 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Pāthikavaggapāḷi.pdf

299 PDF pages · hash `ftzyqE4XeQnDIxGWxrQO6zTA2cs=` · books: s0103m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–269 | s0103m print 1–260 |
| 270–299 | non-book: back matter |

### 2010 edition/Mula/008-Pāthikavaggapāḷi.pdf

302 PDF pages · hash `w3OOyYNt1Ub8p062L7B/s78wNLg=` · books: s0103m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–272 | s0103m print 1–260 |
| 273–302 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Mūlapaṇṇāsapāḷi.pdf

451 PDF pages · hash `inceWLVClkXwFpf6mt1Ch3PLu8U=` · books: s0201m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–430 | s0201m print 1–415 |
| 431–451 | non-book: back matter |

### 2010 edition/Mula/009-Mūlapaṇṇāsapāḷi (only pp1-197).pdf

215 PDF pages · hash `kIByb6rDDG1dr9topYX5BTX04wY=` · books: s0201m · status: confirmed 2026-12-05 (the scan stops at print 197, PDF 215, with no back matter; print 198–415 are not in this PDF)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–215 | s0201m print 1–197 |

- s0201m: print 379 is missing from this scan
- the mapping sends print pages up to 217 page(s) past the end of the PDF

### 1957 edition/2 - Mula - Sutta/Majjhimapaṇṇāsapāḷi.pdf

476 PDF pages · hash `XbGpmyLqP3+eI5CXScg9qMNFZHQ=` · books: s0202m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–445 | s0202m print 1–439 |
| 446–476 | non-book: back matter |

### 2010 edition/Mula/010-Majjhimapaṇṇāsapāḷi.pdf

482 PDF pages · hash `UTQhc2WmnvkpU+cWuYUeLyEzSjU=` · books: s0202m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–449 | s0202m print 1–439 |
| 450–482 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Uparipaṇṇāsapāḷi.pdf

383 PDF pages · hash `fXuZRneH7sYkxEwxHE3HWuyJpbE=` · books: s0203m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–358 | s0203m print 1–352 |
| 359–383 | non-book: back matter |

### 2010 edition/Mula/011-Uparipaṇṇāsapāḷi.pdf

386 PDF pages · hash `TXEHVD81puhAyecc5ncb56EH19c=` · books: s0203m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–362 | s0203m print 1–352 |
| 363–386 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Sagāthāvagga-Nidānavaggasaṃyuttapāḷi.pdf

285 PDF pages · hash `cDTg3BkOMaoVSusWg+pcIYaGjKk=` · books: s0301m, s0302m · status: confirmed 2026-12-05 (s0301m ends at PDF 279; s0302m starts at PDF 280 with no title page between; the scan stops at print 248, PDF 285, with no back matter; print 249–472 are not in this PDF, #1099)

| PDF pages | content |
|---|---|
| 1–37 | non-book: front matter |
| 38–279 | s0301m print 1–242 |
| 280–285 | s0302m print 243–248 |

- the mapping sends print pages up to 224 page(s) past the end of the PDF

### 2010 edition/Mula/012-Sagāthāvagga-Nidānavaggasaṃyuttapāḷi.pdf

558 PDF pages · hash `eHWr/1Y+Z+eq9TzLVb0ezaC+oys=` · books: s0301m, s0302m · status: confirmed 2026-12-05 (the books meet at PDF 284/285 with no title page between; last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–42 | non-book: front matter |
| 43–284 | s0301m print 1–242 |
| 285–514 | s0302m print 243–472 |
| 515–558 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Khandhavagga-Saḷāyatanavaggasaṃyuttapāḷi.pdf

608 PDF pages · hash `Ihtj0EZWZxOlVlhoPVgLw2xjZ5s=` · books: s0303m, s0304m · status: confirmed 2026-12-05 (the books meet at PDF 253/254 with no title page between; last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–253 | s0303m print 1–235 |
| 254–585 | s0304m print 236–567 |
| 586–608 | non-book: back matter |

### 2010 edition/Mula/013-Khandhavagga-Saḷāyatanavaggasaṃyuttapāḷi.pdf

614 PDF pages · hash `tZP9OAi4EOFSmmoGw8DyJq/FwG0=` · books: s0303m, s0304m · status: confirmed 2026-12-05 (the books meet at PDF 257/258 with no title page between; last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–22 | non-book: front matter |
| 23–257 | s0303m print 1–235 |
| 258–589 | s0304m print 236–567 |
| 590–614 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Mahāvaggasaṃyuttapāḷi.pdf

457 PDF pages · hash `RullPcxpSG0kbTxqFYXeqaNmL/4=` · books: s0305m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–433 | s0305m print 1–415 |
| 434–457 | non-book: back matter |

### 2010 edition/Mula/014-Mahāvaggasaṃyuttapāḷi.pdf

462 PDF pages · hash `L8GqHGyZyUYjyMLORl9kXHCxQpQ=` · books: s0305m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–22 | non-book: front matter |
| 23–437 | s0305m print 1–415 |
| 438–462 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Ekaka-Duka-Tika-Catukkanipātapāḷi.pdf

654 PDF pages · hash `h3ZQuxzPBYRwzaLNSIcZew5WTQI=` · books: s0401m, s0402m1, s0402m2, s0402m3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–31 | non-book: front matter |
| 32–79 | s0401m print 1–48 |
| 80–129 | s0402m1 print 49–98 |
| 130–336 | s0402m2 print 99–305 |
| 337–610 | s0402m3 print 307–580 |
| 611–654 | non-book: back matter |

- print 306 is not in this scan: PDF 336 is print 305, the end of the Tikanipāta, and PDF 337 is print 307, the start of the Catukkanipāta. Print 306 was probably a blank page (checked 2026-12-05).

### 2010 edition/Mula/015-Ekaka-Duka-Tika-Catukkanipātapāḷi.pdf

658 PDF pages · hash `QP72hfoNvZ1ofuxKiPgyJKNWw0g=` · books: s0401m, s0402m1, s0402m2, s0402m3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–34 | non-book: front matter |
| 35–82 | s0401m print 1–48 |
| 83–132 | s0402m1 print 49–98 |
| 133–339 | s0402m2 print 99–305 |
| 340 | non-book: between book pages (print 306, a scanned blank page) |
| 341–614 | s0402m3 print 307–580 |
| 615–658 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Pañcaka-Chakka-Sattakanipātapāḷi.pdf

571 PDF pages · hash `CLhJkonFWwsceS0NaBbF8X8DKGw=` · books: s0403m1, s0403m2, s0403m3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–264 | s0403m1 print 1–246 |
| 265–411 | s0403m2 print 247–393 |
| 412–530 | s0403m3 print 395–513 |
| 531–571 | non-book: back matter |

- print 394 is not in this scan: PDF 411 is print 393, the end of the Chakkanipāta, and PDF 412 is print 395, the start of the Sattakanipāta (checked 2026-12-05). The 2010 scan has it as a blank page.

### 2010 edition/Mula/016-Pañcaka-Chakka-Sattaka-nipātapāḷi.pdf

578 PDF pages · hash `Hlw2OpauCEIEP6xExujhQ/27zqQ=` · books: s0403m1, s0403m2, s0403m3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–22 | non-book: front matter |
| 23–268 | s0403m1 print 1–246 |
| 269–415 | s0403m2 print 247–393 |
| 416 | non-book: between book pages (print 394, a scanned blank page) |
| 417–535 | s0403m3 print 395–513 |
| 536–578 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Aṭṭhaka-Navaka-Dasaka-Ekādasakanipātapāḷi.pdf

611 PDF pages · hash `qwGRr7ltgTAB/qvW0KARBRpZFcE=` · books: s0404m1, s0404m2, s0404m3, s0404m4 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–22 | non-book: front matter |
| 23–184 | s0404m1 print 1–162 |
| 185–278 | s0404m2 print 163–256 |
| 279–535 | s0404m3 print 257–513 |
| 536–579 | s0404m4 print 515–558 |
| 580–611 | non-book: back matter |

- print 514 is not in this scan: PDF 535 is print 513, the end of the Dasakanipāta, and PDF 536 is print 515, the start of the Ekādasakanipāta (checked 2026-12-05). The 2010 scan has it as a blank page.

### 2010 edition/Mula/017-Aṭṭhaka-Navaka-Dasaka-Ekādasakanipātapāḷi.pdf

618 PDF pages · hash `zcLMU1qPNRtE+ak7y9WoRxnsfzg=` · books: s0404m1, s0404m2, s0404m3, s0404m4 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–26 | non-book: front matter |
| 27–188 | s0404m1 print 1–162 |
| 189–282 | s0404m2 print 163–256 |
| 283–539 | s0404m3 print 257–513 |
| 540 | non-book: between book pages (print 514, a scanned blank page) |
| 541–584 | s0404m4 print 515–558 |
| 585–618 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi.pdf

554 PDF pages · hash `Dlm9hZQ61Yc56xLsWtGTx2uFZbo=` · books: s0501m, s0502m, s0503m, s0504m, s0505m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–24 | non-book: front matter |
| 25–35 | s0501m print 1–11 |
| 36 | non-book: between book pages (print 12: a placeholder for a blank print page that was not scanned) |
| 37–100 | s0502m print 13–76 |
| 101–217 | s0503m print 77–193 |
| 218 | non-book: between book pages (print 194: a placeholder for a blank print page that was not scanned) |
| 219–301 | s0504m print 195–277 |
| 302 | non-book: between book pages (print 278: a placeholder for a blank print page that was not scanned) |
| 303–479 | s0505m print 279–455 |
| 480–554 | non-book: back matter |

- PDF 301, print 277 (the last page of the Itivuttaka), is a placeholder: the page is missing from this scan and still needs to be scanned (checked 2026-12-05). The 2010 scan has it (PDF 305 of 019-Khuddakapāṭha-…).

### 2010 edition/Mula/019-Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi.pdf

562 PDF pages · hash `MKbkJRWUv/3aXrbjxbMebGWlBME=` · books: s0501m, s0502m, s0503m, s0504m, s0505m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–28 | non-book: front matter |
| 29–39 | s0501m print 1–11 |
| 40 | non-book: between book pages (print 12, a scanned blank page) |
| 41–104 | s0502m print 13–76 |
| 105–221 | s0503m print 77–193 |
| 222 | non-book: between book pages (print 194, a scanned blank page) |
| 223–305 | s0504m print 195–277 |
| 306 | non-book: between book pages (print 278, a scanned blank page) |
| 307–483 | s0505m print 279–455 |
| 484–562 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Vimānavatthu-Petavatthu-Theragāthā-Therīgāthāpāḷi.pdf

544 PDF pages · hash `GIjes6yYhsptelyPZNvyE1mnSYI=` · books: s0506m, s0507m, s0508m, s0509m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–16 | non-book: front matter |
| 17–141 | s0506m print 1–125 |
| 142–233 | s0507m print 127–218 |
| 234–390 | s0508m print 219–375 |
| 391–449 | s0509m print 377–435 |
| 450–544 | non-book: back matter |

- print 126 and print 376 are not in this scan: PDF 141 is print 125 and PDF 142 is print 127; PDF 390 is print 375 and PDF 391 is print 377 (checked 2026-12-05).

### 2010 edition/Mula/020-Vimānavatthu-PetavatthuTheragāthā-Therīgāthāpāḷi.pdf

554 PDF pages · hash `lDVq1QDHmETt0Rw+B7M6NVo03fw=` · books: s0506m, s0507m, s0508m, s0509m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–20 | non-book: front matter |
| 21–145 | s0506m print 1–125 |
| 146 | non-book: between book pages (print 126, blank) |
| 147–238 | s0507m print 127–218 |
| 239–395 | s0508m print 219–375 |
| 396 | non-book: between book pages (print 376, blank) |
| 397–455 | s0509m print 377–435 |
| 456–554 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Apadānapāḷi–1.pdf

551 PDF pages · hash `2T3OV34/2fccbh05EpINgk5ooHk=` · books: s0510m1 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–19 | non-book: front matter |
| 20–464 | s0510m1 print 1–445 |
| 465–551 | non-book: back matter |

### 2010 edition/Mula/021-Apadānapāḷi - 1.pdf

520 PDF pages · hash `x1kstbW+8OT+cXx/6UM2yYmtQSU=` · books: s0510m1 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–24 | non-book: front matter |
| 25–469 | s0510m1 print 1–445 |
| 470–520 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Apadānapāḷi–2- Buddhavaṃsa- Cariyāpiṭakapāḷi.pdf

490 PDF pages · hash `38dsMrQYiSp9vxAU8/Zu+fPvv7M=` · books: s0510m2, s0511m, s0512m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–313 | s0510m2 print 1–298 |
| 314–399 | s0511m print 299–384 |
| 400–435 | s0512m print 385–420 |
| 436–490 | non-book: back matter |

### 2010 edition/Mula/022-Apadānapāḷi – 2 Buddhavaṃsa- Cariyāpiṭakapāḷi (2010).pdf

494 PDF pages · hash `3LfOoWGKadazOpZjZqJZRihjRQQ=` · books: s0510m2, s0511m, s0512m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–316 | s0510m2 print 1–298 |
| 317–402 | s0511m print 299–384 |
| 403–438 | s0512m print 385–420 |
| 439–494 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Jātakapāḷi-1.pdf

518 PDF pages · hash `j3fyX2ya3OYAauGwibJ5eXHbhII=` · books: s0513m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–26 | non-book: front matter |
| 27–426 | s0513m print 1–400 |
| 427–518 | non-book: back matter |

### 2010 edition/Mula/023-Jātakapāḷi-1.pdf

510 PDF pages · hash `yfDVyOM4452UfnGDr+BDyzn2/Eo=` · books: s0513m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–30 | non-book: front matter |
| 31–430 | s0513m print 1–400 |
| 431–510 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Jātakapāḷi-2.pdf

495 PDF pages · hash `sKusv//71WCsIVflZ8bHDTImewE=` · books: s0514m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–4 | non-book: front matter |
| 5–382 | s0514m print 1–378 |
| 383–495 | non-book: back matter |

### 2010 edition/Mula/024-Jātakapāḷi-2.pdf

498 PDF pages · hash `qk6fMjuLzUZx5B6QPpp3IdeJZgo=` · books: s0514m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–386 | s0514m print 1–378 |
| 387–498 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Mahāniddesapāḷi.pdf

486 PDF pages · hash `Hb3n6EXa8p04JCwpShEnPeCcyIY=` · books: s0515m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–4 | non-book: front matter |
| 5–414 | s0515m print 1–410 |
| 415–486 | non-book: back matter |

### 2010 edition/Mula/025-Mahāniddesapāḷi.pdf

490 PDF pages · hash `QnH4QZByOcQf8d0t4nsWpdr2WOs=` · books: s0515m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–418 | s0515m print 1–410 |
| 419–490 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Cūḷaniddesapāḷi.pdf

347 PDF pages · hash `hL4r8ej1cdGJbeGchv6abTPpLb0=` · books: s0516m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–312 | s0516m print 1–307 |
| 313–347 | non-book: back matter |

### 2010 edition/Mula/026-Cūḷaniddesapāḷi.pdf

350 PDF pages · hash `YRgzh1pTJpcl5WyAst8xeKle9Tw=` · books: s0516m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–315 | s0516m print 1–307 |
| 316–350 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Paṭisambhidāmaggapāḷi.pdf

448 PDF pages · hash `NAr8S74yMYa2syJ43Hs5h0f/YDw=` · books: s0517m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–428 | s0517m print 1–419 |
| 429–448 | non-book: back matter |

### 2010 edition/Mula/018-Paṭisambhidāmaggapāḷi.pdf

460 PDF pages · hash `CaFoVCwyEOyzlzcppdlyH+B3eUE=` · books: s0517m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–431 | s0517m print 1–419 |
| 432–460 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Netti-Peṭakopadesapāḷi.pdf

388 PDF pages · hash `VCV4d/o6SeKVc2sGfL85OddUWcY=` · books: s0519m, s0520m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–172 | s0519m print 1–166 |
| 173–347 | s0520m print 167–341 |
| 348–388 | non-book: back matter |

### 2010 edition/Mula/027-Netti-Peṭakopadesapāḷi.pdf

394 PDF pages · hash `tPiT7vZ8bkJT/R+w8jDLcwL/ZcQ=` · books: s0519m, s0520m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–176 | s0519m print 1–166 |
| 177–351 | s0520m print 167–341 |
| 352–394 | non-book: back matter |

### 1957 edition/2 - Mula - Sutta/Milindapañhapāḷi.pdf

458 PDF pages · hash `eT4SCOJkXsxqpuGUzXt/MmALnYk=` · books: s0518m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–422 | s0518m print 1–408 |
| 423–458 | non-book: back matter |

### 2010 edition/Mula/028-Milindapañhapāḷi.pdf

462 PDF pages · hash `lGHEDKZHpBy5fKsemLANpPaU4Zk=` · books: s0518m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–426 | s0518m print 1–408 |
| 427–462 | non-book: back matter |

### 1957 edition/1 - Mula - Vinaya/Pārājikapāḷi.pdf

427 PDF pages · hash `3kyKtb5PcOry+2a6QGscUGyxNNE=` · books: vin01m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–22 | non-book: front matter |
| 23–403 | vin01m print 1–381 |
| 404–427 | non-book: back matter |

### 2010 edition/Mula/001-Pārājikapāḷi.pdf

432 PDF pages · hash `n/qKxe3k43Moq0TGNIWKrAcQRaQ=` · books: vin01m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–24 | non-book: front matter |
| 25–405 | vin01m print 1–381 |
| 406–432 | non-book: back matter |

### 1957 edition/1 - Mula - Vinaya/Pācittiyapāḷi.pdf

505 PDF pages · hash `E1RBkJcOziWzMF50yTUZmDROFCw=` · books: vin02m1 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–484 | vin02m1 print 1–470 |
| 485–505 | non-book: back matter |

### 2010 edition/Mula/002-Pācittiyapāḷi.pdf

516 PDF pages · hash `f2nh4691An65sIoWOHEvZtXV0yg=` · books: vin02m1 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–488 | vin02m1 print 1–470 |
| 489–516 | non-book: back matter |

### 1957 edition/1 - Mula - Vinaya/Mahāvaggapāḷi.pdf

563 PDF pages · hash `/0Hf8VGAH948uDxK+BFSkDLqSic=` · books: vin02m2 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–525 | vin02m2 print 1–511 |
| 526–563 | non-book: back matter |

### 2010 edition/Mula/003-Mahāvaggapāḷi.pdf

678 PDF pages · hash `R/eOULRUyXN8JFV6FHsKFIwFOIQ=` · books: vin02m2 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–529 | vin02m2 print 1–511 |
| 530–678 | non-book: back matter (an extensive index) |

### 1957 edition/1 - Mula - Vinaya/Cūḷavaggapāḷi.pdf

554 PDF pages · hash `T0oYCRsot789+NYr+2B6nTmBqz8=` · books: vin02m3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–518 | vin02m3 print 1–508 |
| 519–554 | non-book: back matter |

### 2010 edition/Mula/004-Cūḷavaggapāḷi.pdf

558 PDF pages · hash `4gOzs0ROkP87IVSxnRLmGXCgWV8=` · books: vin02m3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–522 | vin02m3 print 1–508 |
| 523–558 | non-book: back matter |

### 1957 edition/1 - Mula - Vinaya/Parivārapāḷi.pdf

413 PDF pages · hash `AQIB63D25Z/1oV/FMjeaJZ+GXE4=` · books: vin02m4 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–404 | vin02m4 print 1–390 |
| 405–413 | non-book: back matter |

### 2010 edition/Mula/005-Parivārapāḷi.pdf

446 PDF pages · hash `EkPL79zZb8YKxR2RVdW35GwTKNU=` · books: vin02m4 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–408 | vin02m4 print 1–390 |
| 409–446 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Dhammasaṅgaṇīpāḷi.pdf

326 PDF pages · hash `q4fRivL+0OBTYdctT7FT+SivBNY=` · books: abh01m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–316 | abh01m print 1–298 |
| 317–326 | non-book: back matter |

### 2010 edition/Mula/029-Dhammasaṅgaṇīpāḷi.pdf

330 PDF pages · hash `vTzMFbxHvMtnL8VheNhimfohLT4=` · books: abh01m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–22 | non-book: front matter |
| 23–320 | abh01m print 1–298 |
| 321–330 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Vibhaṅgapāḷi.pdf

476 PDF pages · hash `z2Ck8VaID3KBUHFI6mG3kAeGaY4=` · books: abh02m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–463 | abh02m print 1–453 |
| 464–476 | non-book: back matter |

### 2010 edition/Mula/030-Vibhaṅgapāḷi.pdf

482 PDF pages · hash `t229rkJDWX+ZVAB8RGbjL3w8lAM=` · books: abh02m · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–467 | abh02m print 1–453 |
| 468–482 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Dhātukathā-Puggalapaññattipāḷi.pdf

205 PDF pages · hash `nWmo2s3GQsaz9GEKS0ExzdMgoFc=` · books: abh03m1, abh03m2 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–7 | non-book: front matter |
| 8–107 | abh03m1 print 1–100 |
| 108–192 | abh03m2 print 101–185 |
| 193–205 | non-book: back matter |

### 2010 edition/Mula/031-Dhātukathā-Puggalapaññattipāḷi.pdf

210 PDF pages · hash `QUzWLvy9K4EVB/yvP7oK8NaK4Rs=` · books: abh03m1, abh03m2 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–110 | abh03m1 print 1–100 |
| 111–195 | abh03m2 print 101–185 |
| 196–210 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Kathāvatthupāḷi.pdf

495 PDF pages · hash `mGNCuXW4XPWGI9oT4RSrfW1vlBg=` · books: abh03m3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–469 | abh03m3 print 1–454 |
| 470–495 | non-book: back matter |

### 2010 edition/Mula/032-Kathāvatthupāḷi.pdf

498 PDF pages · hash `cGMk3fRI9w1tykm5n8KN2t71d4w=` · books: abh03m3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–472 | abh03m3 print 1–454 |
| 473–498 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Yamakapāḷi-1.pdf

282 PDF pages · hash `afRwzTxdz0yz3xH2oqSnHLJSr7c=` · books: abh03m4 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–274 | abh03m4 print 1–265 |
| 275–282 | non-book: back matter |

### 2010 edition/Mula/033-Yamakapāḷi-1.pdf

290 PDF pages · hash `wu/qHXBYCYkCmyLEDx6sG2HSRyM=` · books: abh03m4 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–279 | abh03m4 print 1–265 |
| 280–290 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Yamakapāḷi-2.pdf

335 PDF pages · hash `RD3vpAknNllbBf5j6yv/ZSxD39M=` · books: abh03m5 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–11 | non-book: front matter |
| 12–327 | abh03m5 print 1–316 |
| 328–335 | non-book: back matter |

### 2010 edition/Mula/034-Yamakapāḷi-2.pdf

338 PDF pages · hash `AZminMH4mGwNK+N9xJnVK3qDL08=` · books: abh03m5 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–330 | abh03m5 print 1–316 |
| 331–338 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Yamakapāḷi-3.pdf

348 PDF pages · hash `tqQHHKO6bg7qZPsqVf9QXWVYeOY=` · books: abh03m6 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–339 | abh03m6 print 1–330 |
| 340–348 | non-book: back matter |

### 2010 edition/Mula/035-Yamakapāḷi-3.pdf

350 PDF pages · hash `3w1G3GFL/Y2BsrmwOVkzLvt+06o=` · books: abh03m6 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–342 | abh03m6 print 1–330 |
| 343–350 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-1.pdf

498 PDF pages · hash `6pzyGmlL/D4WWqvQ6/Y0s/hRY8M=` · books: abh03m7 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–29 | non-book: front matter |
| 30–493 | abh03m7 print 1–464 |
| 494–498 | non-book: back matter |

### 2010 edition/Mula/036-Paṭṭhānapāḷi-1.pdf

502 PDF pages · hash `WU1qyNKQdpxeZPyQSLH7BqvXZXM=` · books: abh03m7 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–34 | non-book: front matter |
| 35–498 | abh03m7 print 1–464 |
| 499–502 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-2.pdf

531 PDF pages · hash `yyftrOWbRHlZzLZ9a3LL1mtgdfQ=` · books: abh03m8 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–27 | non-book: front matter |
| 28–122 | abh03m8 print 1–95 |
| 123–124 | non-book: between book pages (repeats of print 94 and 95) |
| 125–522 | abh03m8 print 96–493 |
| 523–531 | non-book: back matter |

- PDF 123–124 repeat print 94–95, which are PDF 121–122 (checked 2026-12-05). The repeats should be deleted from the PDF.

### 2010 edition/Mula/037-Paṭṭhānapāḷi-2.pdf

535 PDF pages · hash `hTI/J32QB2fIMv+QAdjB652+sOI=` · books: abh03m8 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–30 | non-book: front matter |
| 31–523 | abh03m8 print 1–493 |
| 524–535 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-3.pdf

621 PDF pages · hash `MwXHO98dzkk+Aw/KiODIpGJ6fbg=` · books: abh03m9 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–611 | abh03m9 print 1–605 |
| 612–621 | non-book: back matter |

### 2010 edition/Mula/038-Paṭṭhānapāḷi-3.pdf

628 PDF pages · hash `u01+JYtwo37irO5FQXxcGeij4tc=` · books: abh03m9 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–617 | abh03m9 print 1–605 |
| 618–628 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-4.pdf

651 PDF pages · hash `k0iZ5/EFRCCJ9M/HeC/LPS1gbiQ=` · books: abh03m10 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–645 | abh03m10 print 1–636 |
| 646–651 | non-book: back matter |

### 2010 edition/Mula/039-Paṭṭhānapāḷi-4.pdf

652 PDF pages · hash `c9UcUtfFJ6C2sVTmAoO2/wKlgWc=` · books: abh03m10 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–648 | abh03m10 print 1–636 |
| 649–652 | non-book: back matter |

### 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-5.pdf

893 PDF pages · hash `qBwk3Z4/Cpfc+mEXzCxd+cvEiRc=` · books: abh03m11 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–447 | abh03m11 print 1–442 |
| 448–457 | another work bound in: Tikatikapaṭṭhānapāḷi, its front matter |
| 458–893 | another work bound in: Tikatikapaṭṭhānapāḷi, its print 1 on PDF 458 (no book mapped to it) |

### 2010 edition/Mula/040-Paṭṭhānapāḷi-5.pdf

458 PDF pages · hash `XtDswq3YrGaghc9RlIb+m3w7b/g=` · books: abh03m11 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–452 | abh03m11 print 1–442 |
| 453–458 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Sīlakkhandhavagga-aṭṭhakathā.pdf

417 PDF pages · hash `Yq3kTbBAq6JdySdXGXibkguS6qg=` · books: s0101a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–353 | s0101a print 1–338 |
| 354–417 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Mahāvagga-aṭṭhakathā.pdf

443 PDF pages · hash `QfkJjCTnMr+O83U/BrrOqlSrCCA=` · books: s0102a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–411 | s0102a print 1–403 |
| 412–443 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Pāthikavagga-aṭṭhakathā.pdf

295 PDF pages · hash `+zrLnLFUN2F2bVlt1b2vbna9VJo=` · books: s0103a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–259 | s0103a print 1–251 |
| 260–295 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Mūlapaṇṇāsa-aṭṭhakathā -1.pdf

446 PDF pages · hash `VXICQ2QGUih8cNI5zCj/Z4zAMIo=` · books: s0201a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–413 | s0201a print 1–398 |
| 414–446 | non-book: back matter |

- s0201a: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)

### 1957 edition/4 - Atthakatha/Mūlapaṇṇāsa-aṭṭhakathā -2.pdf

382 PDF pages · hash `XJh29DNPmOyuMEhvBbvxgJiRmhc=` · books: s0201a (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–3 | non-book: front matter |
| 4–323 | s0201a print 2.1–2.320 |
| 324–382 | non-book: back matter (index) |

### 1957 edition/4 - Atthakatha/Majjhimapaṇṇāsa-aṭṭhakathā.pdf

376 PDF pages · hash `QeDErZ2t+rxFeaNa/3M97t5Z1NA=` · books: s0202a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–314 | s0202a print 1–309 |
| 315–376 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Uparipaṇṇāsa-aṭṭhakathā.pdf

293 PDF pages · hash `XQGXlyc1u3SNkeqto2QKSk2atZA=` · books: s0203a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–259 | s0203a print 1–254 |
| 260–293 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Sagāthāvagga-aṭṭhakathā.pdf

398 PDF pages · hash `+dqnNzLPlj6mZMCxbHVO8c9ZZSs=` · books: s0301a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–23 | non-book: front matter |
| 24–348 | s0301a print 1–325 |
| 349–398 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Nidānavagga-Khandhavagga-aṭṭhakathā.pdf

389 PDF pages · hash `WAITxVq9e9dcJiFuxNq/YQ/PZIs=` · books: s0302a, s0303a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–17 | non-book: front matter |
| 18–244 | s0302a print 1–227 |
| 245–340 | s0303a print 229–324 |
| 341–389 | non-book: back matter |

- Print 228 (between s0302a, ending on 227 at PDF 244, and s0303a, starting on 229 at PDF 245) is not in the scan; presumably blank. Missing blank pages get placeholders [fsnow standing rule], so it needs one after PDF 244. The mapping already skips it. [fsnow, 2026-12-07: "244 / 227 is the end / 245/229 is the beginning of the next book"]

### 1957 edition/4 - Atthakatha/Saḷāyatanavagga-Mahāvagga-aṭṭhakathā.pdf

421 PDF pages · hash `2g+2gdn6nYdPEKfyuHMa/pEDmx0=` · books: s0304a, s0305a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–22 | non-book: front matter |
| 23–174 | s0304a print 1–152 |
| 175–363 | s0305a print 153–341 |
| 364–421 | non-book: back matter |

- Print 153 (PDF 175), the first page of s0305a, is misprinted "155"; the real 155 is two pages later. The content is in order. [fsnow, 2026-12-07]

### 1957 edition/4 - Atthakatha/Ekakanipāta-aṭṭhakathā.pdf

484 PDF pages · hash `BzuOxHwibLn7gnryC09nhNI+Y7E=` · books: s0401a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–431 | s0401a print 1–416 |
| 432–484 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Duka-tika-catukkanipāta-aṭṭhakathā.pdf

511 PDF pages · hash `xMMwUf3W9JrnuGjw+RCzRKS78I4=` · books: s0402a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–415 | s0402a print 1–397 |
| 416–511 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Pañcakanipātādi-aṭṭhakathā.pdf

392 PDF pages · hash `PwL+ktJWWBmYJ8Jwtz82dzrQLL4=` · books: s0403a, s0404a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–26 | non-book: front matter |
| 27–217 | s0403a print 1–191 |
| 218 | placeholder: print 192 is blank in the printed book [fsnow] |
| 219–383 | s0404a print 193–357 |
| 384–392 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Khuddakapāṭha-aṭṭhakathā.pdf

266 PDF pages · hash `6BaS2tEhoPfDC9vWH3z4kr4vrzw=` · books: s0501a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–16 | non-book: front matter |
| 17–232 | s0501a print 1–216 |
| 233–266 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Dhammapada-aṭṭhakathā-1.pdf

500 PDF pages · hash `XkmeTZReIzvH5bC+TGBwMBqLl1A=` · books: s0502a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–7 | non-book: front matter |
| 8–454 | s0502a print 1–447 |
| 455–500 | non-book: back matter |

- s0502a: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)

### 1957 edition/4 - Atthakatha/Dhammapada-aṭṭhakathā-2.pdf

527 PDF pages · hash `LPBpZri3WeGn/5ZSuYORQCDqaCk=` · books: s0502a (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–468 | s0502a print 2.1–2.456 |
| 469–527 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Udāna-aṭṭhakathā.pdf

474 PDF pages · hash `zMd63p3rwpTwAHqKI8IVRvRJ0qc=` · books: s0503a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–399 | s0503a print 1–393 |
| 400–474 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Itivuttaka-aṭṭhakathā.pdf

435 PDF pages · hash `DSYYrMnJoRKYMlt3qUX3Q/c7oZs=` · books: s0504a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–7 | non-book: front matter |
| 8–362 | s0504a print 1–355 |
| 363–435 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Suttanipāta-aṭṭhakathā - 1.pdf

388 PDF pages · hash `4WgK6uJ2SQgTAdCetI24S1x32yo=` · books: s0505a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–3 | non-book: front matter |
| 4–317 | s0505a print 1–314 |
| 318–388 | non-book: back matter |

- s0505a: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)

### 1957 edition/4 - Atthakatha/Suttanipāta-aṭṭhakathā - 2.pdf

421 PDF pages · hash `RuhYq9bBfegzMjtmn+kzuSUMGv8=` · books: s0505a (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–329 | s0505a print 2.1–2.324 |
| 330–421 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Vimānavatthu-aṭṭhakathā.pdf

430 PDF pages · hash `5C9UszLF+zNSrqRhvgXNRywBFh0=` · books: s0506a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–341 | s0506a print 1–335 |
| 342–430 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Petavatthu-aṭṭhakathā.pdf

361 PDF pages · hash `Cx2+QUVZ+cRmp9/9jY519t6it6Y=` · books: s0507a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–275 | s0507a print 1–270 |
| 276–361 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Theragāthā-aṭṭhakathā-1.pdf

643 PDF pages · hash `bTGcCxzTZkDhs65aFXMnYAoMbIQ=` · books: s0508a1 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–495 | s0508a1 print 1–485 |
| 496–643 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Theragāthā-aṭṭhakathā-2.pdf

688 PDF pages · hash `Goj3hSsV4Nvb/w8FgU5G27kEV14=` · books: s0508a2 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–552 | s0508a2 print 1–546 |
| 553–688 | non-book: back matter |

- s0508a2: the XML has no M marker for print 2.360. PDF 366 is print 360, which begins at verse 955 ("Guṇahīnāpi saṅghamhi…") [fsnow]; the marker belongs immediately before that verse (for tipitaka-xml).

### 1957 edition/4 - Atthakatha/Therīgāthā-aṭṭhakathā.pdf

395 PDF pages · hash `K37+EUdOAWqSnWYHkiCphCIBuOc=` · books: s0509a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–311 | s0509a print 1–305 |
| 312–395 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Apadāna-aṭṭhakathā-1.pdf

442 PDF pages · hash `ZZx53zzIkplk/GxjNqZeMn6nQjw=` · books: s0510a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–3 | non-book: front matter |
| 4–355 | s0510a print 1–352 |
| 356–442 | non-book: back matter |

- s0510a: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)

### 1957 edition/4 - Atthakatha/Apadāna-aṭṭhakathā-2.pdf

371 PDF pages · hash `KUwpuVDy9j3MCnV3GEJ+K1Wc/QQ=` · books: s0510a (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–315 | s0510a print 2.1–2.303 |
| 316–371 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Buddhavaṃsa-aṭṭhakathā.pdf

451 PDF pages · hash `tsfx4NgJWfWoooJYQsrKk/vF+Go=` · books: s0511a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–4 | non-book: front matter |
| 5–358 | s0511a print 1–354 |
| 359–451 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Cariyāpiṭaka-aṭṭhakathā.pdf

384 PDF pages · hash `QanA4ssdOqr3HMP+sEsvuTB+nu8=` · books: s0512a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–4 | non-book: front matter |
| 5–332 | s0512a print 1–328 |
| 333–384 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-1.pdf

628 PDF pages · hash `yo4lofGJV0IWU70wtwRVvTU+x/o=` · books: s0513a1 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–547 | s0513a1 print 1–538 |
| 548–628 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-2.pdf

487 PDF pages · hash `+yswNIMzLVjFCJ/HgZm2fBbwU24=` · books: s0513a2 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–417 | s0513a2 print 1–408 |
| 418–487 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-3.pdf

623 PDF pages · hash `xHn//SNhCcD1yIYTOACdz2SS4QY=` · books: s0513a3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–416 | s0513a3 print 1–407 |
| 417–418 | duplicate scans: PDF 417 is a second copy of print 406, PDF 418 a second copy of print 407 [fsnow] |
| 419–528 | s0513a3 print 408–517 |
| 529–623 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-4.pdf

615 PDF pages · hash `jyTk3xWgD+FKqIYp5qX9HdbQp3w=` · books: s0513a4 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–510 | s0513a4 print 1–504 |
| 511–615 | non-book: back matter |

- s0513a4: page numbering starts over at 5.1, in Jātaka-aṭṭhakathā-5.pdf, which it shares with s0514a1, mapped by volume (#546)

### 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-5.pdf

679 PDF pages · hash `r8SQYHu0zMVrBYdTgZWvsIpFo5w=` · books: s0513a4 (volume 5), s0514a1 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan); s0513a4's run confirmed 2026-12-13 (#546)

| PDF pages | content |
|---|---|
| 1–4 | non-book: front matter |
| 5–79 | s0513a4 print 5.1–5.75 |
| 80–115 | s0513a4 print 5.78–5.113 |
| 116–555 | s0514a1 print 114–553 |
| 556–679 | non-book: back matter |

- **Print 5.76–5.77 are missing from this scan** (found 2026-12-13); both carry text. PDF 79 is print 75 and PDF 80 is print 78. The mapping lists them as missing. A repaired copy with placeholders (hash `ZuEK6c72G7PQ4v3c7lVVQGK4XsM=`, 681 pages) was uploaded to SharePoint 2026-12-14; it needs a rescan of the two pages. On it s0514a1 starts two pages later (print 114 at PDF 118), and Sources.cs has a version entry for that.

### 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-6.pdf

340 PDF pages · hash `PqM1eF24EmPY8cUqKr/5w4NRVQI=` · books: s0514a2 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–3 | non-book: front matter |
| 4–335 | s0514a2 print 1–332 |
| 336–340 | non-book: back matter |

- s0514a2: print 6.38 and 6.118 are blank in the printed book; PDF 41 and 121 are their existing placeholders, so the XML rightly has no markers for them [fsnow].

### 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-7.pdf

498 PDF pages · hash `LlFJbfvG1c/5YybLPzi2bIgAx0A=` · books: s0514a3 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–3 | non-book: front matter |
| 4–390 | s0514a3 print 1–387 |
| 391–498 | non-book: back matter |

- s0514a3: print 7.2 and 7.3 are missing from the scan; PDF 5 and 6 are their existing placeholders. They need a rescan [fsnow]. Print 7.150 is blank in the printed book; PDF 153 is its existing placeholder, so the XML rightly has no 7.150 marker [fsnow].

### 1957 edition/4 - Atthakatha/Mahāniddesa-aṭṭhakathā.pdf

539 PDF pages · hash `lZpE0kuyG/u4p7dW23S4Peq/qVM=` · books: s0515a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–3 | non-book: front matter |
| 4–422 | s0515a print 1–419 |
| 423–539 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Cūḷaniddesa-aṭṭhakathā Netti-aṭṭhakathā.pdf

515 PDF pages · hash `dmzsUciIETb1wQzzaTXnUBuj2A0=` · books: s0516a, s0519a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–4 | non-book: front matter |
| 5–144 | s0516a print 1–140 |
| 145–178 | non-book: Cūḷaniddesa-aṭṭhakathā back matter [fsnow] |
| 179–180 | non-book: Netti-aṭṭhakathā front matter [fsnow] |
| 181–456 | s0519a print 1–276 |
| 457–515 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Paṭisambhidāmagga-aṭṭhakathā-1.pdf

406 PDF pages · hash `6tRPCcx6FhaOcPaqmiCHl0alkvQ=` · books: s0517a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–350 | s0517a print 1–345 |
| 351–406 | non-book: back matter |

- s0517a: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)

### 1957 edition/4 - Atthakatha/Paṭisambhidāmagga-aṭṭhakathā-2.pdf

396 PDF pages · hash `5UAL9wz5KEYHbAGYSnqg58PAzuc=` · books: s0517a (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–95 | s0517a print 2.1–2.89 |
| 96–327 | s0517a print 2.92–2.323 |
| 328–396 | non-book: back matter (index), from print 325 |

- **Print 2.90–2.91 are missing from this scan** (found 2026-12-13); both carry text. PDF 95 is print 89 and PDF 96 is print 92. The mapping lists them as missing. A repaired copy with placeholders (hash `NWYENH4ylTvJgz1j43fqKuqsbuI=`, 399 pages) was uploaded to SharePoint 2026-12-14. A rebuild with 324 as a blank page (`h7mUuoUgYcdUtCYGuHHbEgSJNNU=`, same pages) replaced it on SharePoint the same day. Print 2.90–2.91 still need a rescan.
- Print 324 is missing too: PDF 327 is print 323, the last page of the book, and PDF 328 is print 325, where the index opens. It is taken to be blank: [fsnow, 2026-12-14] "print 324 is probably blank. The index usually follows the last text page (niṭṭhitā) so a one-page back matter page of some different type is unlikely. Let's assume blank"

### 1957 edition/4 - Atthakatha/Pārājikakaṇḍa-aṭṭhakathā-1.pdf

401 PDF pages · hash `5JtoIlHghSt/L1OdbP6fqYrADWs=` · books: vin01a · status: confirmed 2026-12-05 against the scan; the mapping is wrong for this hash (see notes)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–271 | vin01a print 1–257 |
| 272–358 | vin01a print 260–346 |
| 359–401 | non-book: back matter, from print 347 |

- **Print 258–259 are missing from this scan** (found 2026-12-05): PDF 271 is print 257 and PDF 272 is print 260. The version entry for this hash in Sources.cs lists no missing pages, so View Source opens every page from print 258 on two PDF pages too late. The old copy's two extra pages after print 135 were removed correctly: PDF 149 is print 135 and PDF 150 is print 136.
- The page markers near the end of the book were corrected on 2026-12-05. Before the fix the last marker was off by one page, and the ten or so before it were off by a quarter to half a page. Print 346 now has its own marker; the page holds the closing verses of the second pārājika and the heading of the third.
- vin01a: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546).

### 1957 edition/4 - Atthakatha/Pārājikakaṇḍa-aṭṭhakathā-2.pdf

350 PDF pages · hash `9CBBkr33fgLXA7Se8YC2Wz8Uanw=` · books: vin01a (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–317 | vin01a print 2.1–2.312 |
| 318–350 | non-book: back matter (index) |

### 1957 edition/4 - Atthakatha/Pācityādi-aṭṭhakathā.pdf

490 PDF pages · hash `SQRURAhSoUKeAXhFgGTpmyPEKEI=` · books: vin02a1, vin02a2 · status: confirmed 2026-12-05 against the scan

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–241 | vin02a1 print 1–231 |
| 242–446 | vin02a2 print 233–437 (PDF 242 is the title page of the Mahāvagga-aṭṭhakathā, with the start of its text) |
| 447–490 | non-book: back matter |

- **Print 232 is not in this scan.** PDF 241 is print 231, the last page of vin02a1, and PDF 242 is print 233. Print 232 falls between the two books and was presumably blank. A placeholder belongs after PDF 241.

### 1957 edition/4 - Atthakatha/Cūḷavaggādi-aṭṭhakathā.pdf

304 PDF pages · hash `NKsW1L6VVMZuuUiEQ+zrhdNQ6Q0=` · books: vin02a3, vin02a4 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–11 | non-book: front matter |
| 12–147 | vin02a3 print 1–136 |
| 148–276 | vin02a4 print 137–265 |
| 277–304 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Dhammasaṅgaṇī-aṭṭhakathā.pdf

513 PDF pages · hash `/uagkXY/xYPa2RSRfCiFrUvSGzI=` · books: abh01a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–13 | non-book: front matter |
| 14–467 | abh01a print 1–454 |
| 468–513 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Vibhaṅga-aṭṭhakathā.pdf

531 PDF pages · hash `zdM9mfyrJztQJoE1Zzvc4z6Z/FQ=` · books: abh02a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–516 | abh02a print 1–508 |
| 517–531 | non-book: back matter |

### 1957 edition/4 - Atthakatha/Pañcappakaraṇa-aṭṭhakathā.pdf

538 PDF pages · hash `ybj/ERY5/XsosWBIxPnUsQUZWrY=` · books: abh03a · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–511 | abh03a print 1–499 |
| 512–538 | non-book: back matter |

- Print 24 is a blank page with no marker in the XML; this scan has a placeholder page for it.

### 1957 edition/5 - Tika_/Sīlakkhandhavagga-ṭīkā.pdf

445 PDF pages · hash `dBTVlrh/hNpQbHPr5Ko0AbNy0ng=` · books: s0101t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–17 | non-book: front matter |
| 18–422 | s0101t print 1–405 |
| 423–445 | non-book: back matter |

### 1957 edition/5 - Tika_/Mahāvagga-ṭīkā.pdf

396 PDF pages · hash `xrd7aSAY3Xof+zwqB//ygf9aDHo=` · books: s0102t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–367 | s0102t print 1–358 |
| 368–396 | non-book: back matter |

### 1957 edition/5 - Tika_/Pāthikavagga-ṭīkā.pdf

321 PDF pages · hash `0SLJWG9jru5OsQ+06l9ra66WXHI=` · books: s0103t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–300 | s0103t print 1–292 |
| 301–321 | non-book: back matter |

### 1957 edition/5 - Tika_/Sīlakkhandhavagga-abhinavaṭīkā-1.pdf

528 PDF pages · hash `Ayw3YhM8O/OLrr7Ag0HJYLAuThc=` · books: s0104t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–4 | non-book: front matter |
| 5–504 | s0104t print 1–500 |
| 505–528 | non-book: back matter |

### 1957 edition/5 - Tika_/Sīlakkhandhavagga-abhinavaṭīkā-2.pdf

470 PDF pages · hash `EXDolbDopV5sYaVG4cu3Yu2EPno=` · books: s0105t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–7 | non-book: front matter |
| 8–444 | s0105t print 1–437 |
| 445–470 | non-book: back matter |

### 1957 edition/5 - Tika_/Mūlapaṇṇāsa-ṭīkā-1.pdf

428 PDF pages · hash `YG4xbiHClTGGFvW4WvU4nee/16E=` · books: s0201t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–409 | s0201t print 1–394 |
| 410–428 | non-book: back matter |

- s0201t: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)

### 1957 edition/5 - Tika_/Mūlapaṇṇāsa-ṭīkā-2.pdf

354 PDF pages · hash `hs84+WfcQNOkiwhbEopCVIcQ5kg=` · books: s0201t (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–329 | s0201t print 2.1–2.324 |
| 330–354 | non-book: back matter |

### 1957 edition/5 - Tika_/Majjhimapaṇṇāsa-Uparipaṇṇāsa-ṭīkā.pdf

471 PDF pages · hash `WIinMGkWPY4pnmpAgZrlcfQg8iA=` · books: s0202t, s0203t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–217 | s0202t print 1–209 |
| 218–449 | s0203t print 211–442 |
| 450–471 | non-book: back matter |

- **Print 210 is not in this scan.** PDF 217 is print 209, the last page of s0202t, and PDF 218 is print 211. Print 210 falls between the two books and is blank. A placeholder belongs after PDF 217 (found 2026-12-05).

### 1957 edition/5 - Tika_/Saṃyuttaṭīkā -1.pdf

393 PDF pages · hash `FkHEsL5WzxPW8JIbWfzIK1Oj07g=` · books: s0301t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–21 | non-book: front matter |
| 22–366 | s0301t print 1–345 |
| 367–393 | non-book: back matter |

### 1957 edition/5 - Tika_/Saṃyuttaṭīkā -2.pdf

617 PDF pages · hash `gmwr9eugHnpE8ogT3yjJJXQUKJw=` · books: s0302t, s0303t, s0304t, s0305t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–35 | non-book: front matter |
| 36–235 | s0302t print 1–200 |
| 236–314 | s0303t print 201–279 |
| 315–425 | s0304t print 281–391 |
| 426–584 | s0305t print 393–551 |
| 585–617 | non-book: back matter |

- **Print 280 and print 392 are not in this scan** (found 2026-12-05). PDF 314 is print 279, the last page of s0303t, and PDF 315 is print 281. PDF 425 is print 391, the last page of s0304t, and PDF 426 is print 393. Each missing page falls between two books, and each needs a placeholder: after PDF 314 and after PDF 425.

### 1957 edition/5 - Tika_/Ekakanipāta-ṭīkā.pdf

320 PDF pages · hash `m9XsEV0tmJQ5JcVCKDCVoEzeptk=` · books: s0401t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–303 | s0401t print 1–288 |
| 304–320 | non-book: back matter |

### 1957 edition/5 - Tika_/Duka-tika-catukkanipāta-ṭīkā.pdf

437 PDF pages · hash `hR1MEuA92OkVsizVwvDgs85LXBc=` · books: s0402t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–16 | non-book: front matter |
| 17–412 | s0402t print 1–396 |
| 413–437 | non-book: back matter |

### 1957 edition/5 - Tika_/Pañcakanipātādi-ṭīkā.pdf

409 PDF pages · hash `4r/swzBJkrdwepc+g6FGaDZ6Fsc=` · books: s0403t, s0404t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–220 | s0403t print 1–202 |
| 221–389 | s0404t print 203–371 |
| 390–409 | non-book: back matter |

- Print 148 (s0403t) and print 266 (s0404t) are blank pages with no marker in the XML; this scan has placeholder pages for them at PDF 166 and PDF 284.

### 1957 edition/5 - Tika_/Nettiṭīkā - Nettivibhāvinī.pdf

533 PDF pages · hash `HiMtXvTqjDzJEsv22/rUMLjZD0k=` · books: s0519t, s0501t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–157 | s0519t print 1–151 |
| 158–165 | non-book: between book pages |
| 166–521 | s0501t print 1–356 |
| 522–533 | non-book: back matter |

### 1957 edition/5 - Tika_/Sāratthadīpanī-ṭīkā-1.pdf

520 PDF pages · hash `B0+zjrpZfTURIfADUj6EHwTMZjY=` · books: vin01t1 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–13 | non-book: front matter |
| 14–473 | vin01t1 print 1–460 |
| 474–520 | non-book: back matter |

### 1957 edition/5 - Tika_/Sāratthadīpanī-ṭīkā-2.pdf

510 PDF pages · hash `jcZ4B4arzGYdcwlVoOKDpP4qiMM=` · books: vin01t2 · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–456 | vin01t2 print 1–448 |
| 457–510 | non-book: back matter |

### 1957 edition/5 - Tika_/Sāratthadīpanī-ṭīkā-3.pdf

565 PDF pages · hash `zBDUuJJsGMZKZTRgqKrwjeMW9DM=` · books: vin02t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–20 | non-book: front matter |
| 21–516 | vin02t print 1–496 |
| 517–565 | non-book: back matter |

- Print 130 and print 364 are blank pages with no marker in the XML; this scan has placeholder pages for them at PDF 150 and PDF 384.

### 1957 edition/5 - Tika_/Dvematika_Bhikkhupatimokkha_Bhikkhunipatimokkhapatha.pdf

160 PDF pages · hash `dRtiDu4uhfObL8y8WWRSTLpAAiA=` · books: vin04t (mapped, wrongly) · status: checked 2026-12-05 against the scan; this is not vin04t's source

| PDF pages | content |
|---|---|
| 1–29 | non-book: front matter |
| 30–158 | a separate edition of the pātimokkha texts, print 1–129, ending with a niṭṭhita heading |
| 159–160 | non-book: back matter |

- **This PDF is not the source of vin04t's page numbers** (found 2026-12-05). Its print 1–80 fall on the same pages as vin04t's, but after that its text runs on to print 129, and the closing niṭṭhita heading is there. In vin04t, the Bhikkhunīpātimokkha ends on print 81 and the Kaṅkhāvitaraṇī-aṭṭhakathā follows. vin04t's source is Kaṅkhāvitaraṇī-aṭṭhakathā.pdf (next section). The mapping sends vin04t print 132 onward past the end of this PDF.


### 1957 edition/5 - Tika_/Kaṅkhāvitaraṇī-aṭṭhakathā.pdf

417 PDF pages · hash `685TfCy+wz3XGxoc5TAtxEo1R/o=` · books: vin04t (not mapped today) · status: confirmed 2026-12-05 against the scan

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–99 | vin04t print 1–81: Bhikkhupātimokkha and Bhikkhunīpātimokkha |
| 100–374 | vin04t print 83–357: Kaṅkhāvitaraṇī-aṭṭhakathā |
| 375–417 | non-book: back matter |

- **This is vin04t's source** (found 2026-12-05): print 1 is PDF 19 and print 357 is PDF 374. Sources.cs maps vin04t to the Dvemātikā PDF instead.
- **Print 82 is a blank page, not scanned.** PDF 99 is print 81, the last page of the Bhikkhunīpātimokkha, and PDF 100 is print 83, where the Kaṅkhāvitaraṇī begins. A placeholder belongs after PDF 99. The XML has no marker for print 82.
### 1957 edition/5 - Tika_/Vinayasaṅgahaṭṭhakathā.pdf

474 PDF pages · hash `neVqfeCsNbVEZ74xyRS+iaeyQB0=` · books: vin05t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–473 | vin05t print 1–468 |
| 474 | non-book: back matter |

- Print 204, 206, 210 and 212 are "missing from this scan" placeholder pages (PDF 209, 211, 215, 217); those pages carry text and need a rescan from another copy. Print 112 is at PDF 117 and print 213 at PDF 218: the old copy's ten extra pages after print 111 are gone, and print 202–212 are in order.

### 1957 edition/5 - Tika_/Vajirabuddhi-ṭīkā.pdf

652 PDF pages · hash `NxB4zq+Bem/5jHiy+r+wzpvBc7I=` · books: vin06t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–22 | non-book: front matter |
| 23–607 | vin06t print 1–585 |
| 608–652 | non-book: back matter |

- Print 390 and print 506 have no marker in the XML; this scan has placeholder pages for them at PDF 412 and PDF 528.

### 1957 edition/5 - Tika_/Vimativinodanī-ṭīkā-1.pdf

405 PDF pages · hash `eexd5mqBXbcSWLAZCbUDLThyb7o=` · books: vin07t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–370 | vin07t print 1–362 |
| 371–405 | non-book: back matter |

- vin07t: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)

### 1957 edition/5 - Tika_/Vimativinodanī-ṭīkā-2.pdf

361 PDF pages · hash `8cRar8An2c2428Me63y0ykY6XZE=` · books: vin07t (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–17 | non-book: front matter |
| 18–82 | vin07t print 2.1–2.65 |
| 83–97 | vin07t print 2.67–2.81 |
| 98–284 | vin07t print 2.83–2.269 |
| 285–336 | vin07t print 2.271–2.322 |
| 337–361 | non-book: back matter (index from PDF 339) |

- **The blank print pages 2.66, 2.82 and 2.270 were not scanned** (found 2026-12-13) and have no placeholders. The mapping lists them as missing. A repaired copy with placeholders (hash `7UqmyPPp5l8YD8RCkYRcloZWy98=`, 364 pages) was uploaded to SharePoint 2026-12-14.

### 1957 edition/5 - Tika_/Vinayalankara Tika Part - 1.pdf

220 PDF pages · hash `6ypvPvopxAvmpi5DhNe0rqD/I4c=` · books: vin08t · status: drafted from the page markers

| PDF pages | content |
|---|---|
| 1–3 | non-book: front matter |
| 4–220 | vin08t print 1–217 |

- vin08t: two printed pages per PDF page (#1167); the ranges below are not valid until the scan is split
- vin08t: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)
- the mapping sends print pages up to 207 page(s) past the end of the PDF

### 1957 edition/5 - Tika_/Vinayalankara Tika - 2.pdf

229 PDF pages · hash `GxjwE4+pLej0tF9yKqCKGqKBJDI=` · books: vin08t (volume 2) · status: drafted (two-page scan, #1167)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6– | vin08t volume 2, two printed pages to a PDF page; print 2.1 is the right half of PDF 6 |

- Two printed pages on each PDF page, like volume 1 (#1167), so only print 1 opens right. A split copy (hash `IoC48HLEn/VIX/lGXDuNWHQh5Nc=`, 458 pages, print 1 at PDF 12) was uploaded to SharePoint 2026-12-14; Sources.cs maps it.

### 1957 edition/5 - Tika_/Kaṅkhāvitaraṇī purāṇa-abhinava-ṭīkā.pdf

526 PDF pages · hash `bw5rmQnByMUxjO8bO+lz2LGYckM=` · books: vin09t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–507 | vin09t print 1–489 |
| 508–526 | non-book: back matter |

- Print 118, 416, 417 and 450 are placeholder pages in this scan (PDF 136, 434, 435, 468). The XML has no markers for 118 and 450.
- Print 452 (PDF 470) carries the misprinted page number 152. Its content was checked: it is print 452, in its right place, not a page out of order.

### 1957 edition/5 - Tika_/Vinayavinicchayo-uttaravinicchayo.pdf

416 PDF pages · hash `DfLoqSoDmDmzV9Sk7T0LLzF/4Ms=` · books: vin10t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–409 | vin10t print 1–395 |
| 410–416 | non-book: back matter |

### 1957 edition/5 - Tika_/Vinayavinicchaya Tika Part 1.pdf

612 PDF pages · hash `cYWUbbNJxgaXkONwP5xlqBHD5rk=` · books: vin11t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–585 | vin11t print 1–571 |
| 586–612 | non-book: back matter |

- vin11t: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)

### 1957 edition/5 - Tika_/Vinayavinicchaya Tika Part 2.pdf

562 PDF pages · hash `Hw/Sfy+fazBWhyHy064FS88vxBU=` · books: vin11t (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–538 | vin11t print 2.1–2.530 |
| 539–562 | non-book: back matter |

- The blank print 2.128 and 2.400 are scanned, and print 2.500–2.501 are placeholder pages, so nothing is missing.

### 1957 edition/5 - Tika_/Pacityadiyojanapali-1-2.pdf

394 PDF pages · hash `tVT47LilktY/UrgqGmjISdt3GD4=` · books: vin12t · status: drafted from the page markers

| PDF pages | content |
|---|---|
| 1–11 | non-book: front matter |
| 12–394 | vin12t print 1–383 |

- vin12t: two printed pages per PDF page (#1167); the ranges below are not valid until the scan is split
- vin12t: print 408 is missing from this scan
- vin12t: print 546 is missing from this scan
- [observed, fsnow checking on screen, 2026-12-14] The split copy (hash `LpAWPeBo26IIBxJtVpLxFud59cY=`, 786 pages, #1167) runs straight through: print 1–655 at PDF 49–703, with 408 and 546 present as scanned blank pages.
- the mapping sends print pages up to 270 page(s) past the end of the PDF

### 1957 edition/5 - Tika_/Khuddasikkhā-mūlasikkhā.pdf

535 PDF pages · hash `8dpTHx/4GZ/UuovEyXg7OWOvrvk=` · books: vin13t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–512 | vin13t print 1–498 |
| 513–535 | non-book: back matter |

- Print 46 is a placeholder page (PDF 60) for a page with text; it needs a rescan from another copy.
- Print 58, 236 and 442 are blank pages with no marker in the XML; this scan has placeholder pages for them at PDF 72, 250 and 456.
- The old copy's two extra pages after print 427 are gone: print 428 is PDF 442.

### 1957 edition/5 - Tika_/Dhammasaṅgaṇī-mūlaṭīkā-anuṭīkā.pdf

465 PDF pages · hash `o69JCAwEaehiFU+TWiI4DrWcx6w=` · books: abh01t, abh04t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–218 | abh01t print 1–203 |
| 219–238 | non-book: between book pages |
| 239–458 | abh04t print 1–220 |
| 459–465 | non-book: back matter |

### 1957 edition/5 - Tika_/Vibhaṅga-mūlaṭīkā-anuṭīkā.pdf

505 PDF pages · hash `l5Sldb6kUSnwmD6RVtJiWj6oidk=` · books: abh02t · status: confirmed 2026-12-06 against the scan

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–243 | abh02t print 1–235 |
| 244–263 | non-book: between book pages |
| 264–266 | abh02t second run (the next book in the volume), print 1–3 |
| 267–268 | duplicates of second-run print 2–3 |
| 269–494 | abh02t second run, print 4–229 |
| 495–505 | non-book: back matter |

- abh02t: page numbering starts over at 0.1 within one volume, at the second text, the Vibhaṅga-anuṭīkā (div `abh2a`). [observed] Since #1205 the reader tells the texts apart by their div, and `abh2a` has its own mapping in `Sources.cs`: start 264, with the repeat below as `extraPagesAfter` { 3, 3 } on this copy.
- **PDF 267–268 duplicate the second run's print 2–3** (PDF 265–266) (found 2026-12-06). The repaired copy (hash `ubEpFTBoHU6S1R4pP1WKmeeh8Rs=`, on SharePoint since 2026-12-06) drops them; `abh2a` maps on it at start 264 with no extra pages, so print 229 is PDF 492. [observed, fsnow checking each on screen, 2026-12-14] On that copy print 1, 4 and 229 open PDF 264, 267 and 492.

### 1957 edition/5 - Tika_/Pañcappakaraṇa-mūlaṭīkā-anuṭīkā.pdf

621 PDF pages · hash `xfiHVxwn5aWXd/pHxIkivff14uk=` · books: abh03t, abh05t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–19 | non-book: front matter |
| 20–267 | abh03t print 1–248 |
| 268–287 | non-book: between book pages |
| 288–610 | abh05t print 1–323 |
| 611–621 | non-book: back matter |

- Placeholder pages in this scan, each for a print page with no marker in the XML: abh03t print 46 (PDF 65); abh05t print 34, 56 and 158 (PDF 321, 343, 445).

### 1957 edition/5 - Tika_/Abhidhammavatara etc..pdf

250 PDF pages · hash `siTuduhn/+cRuzlhbIo+o1wHx+g=` · books: abh06t · status: drafted from the page markers

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–192 | abh06t print 1–186 |
| 193–250 | non-book: back matter |

- abh06t: two printed pages per PDF page (#1167); the ranges below are not valid until the scan is split
- abh06t: four texts, each numbering its pages from 0.1 (divs `abh06t_1` to `abh06t_4`, tipitaka-xml #3412). [observed, fsnow checking each start and end on screen, 2026-12-14] On the split copy (hash `aaUK7dwc8gBaXa34l4K0T9+inQQ=`, 499 pages) each runs straight through, the later three after two contents pages each: print 1–186 at PDF 13–198, 1–160 at 201–360, 1–100 at 363–462, 1–34 at 465–498. `Sources.cs` maps the later three by div (#1205).

### 1957 edition/5 - Tika_/Tika-Abhidhammatthasangaho.pdf

163 PDF pages · hash `dSTfpiHAXHXdk6YqjwqTDB7gr00=` · books: abh07t · status: drafted from the page markers

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–163 | abh07t print 1–153 |

- abh07t: two printed pages per PDF page (#1167); the ranges below are not valid until the scan is split
- the mapping sends print pages up to 126 page(s) past the end of the PDF

### 1957 edition/5 - Tika_/Abhidhammāvatāra purāṇa-abhinava-ṭīkā-1.pdf

396 PDF pages · hash `Mmg/q2LWK55oVHbrqRanIqSN9iI=` · books: abh08t · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–369 | abh08t print 1–360 |
| 370–396 | non-book: back matter |

- abh08t: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)
- abh08t's volume 1 markers switch prefix from 0. to 1. at print 139 (0.0138 is followed by 1.0139); the numbering itself runs straight through 360.

### 1957 edition/5 - Tika_/Abhidhammavatara Abhinava Tika-2.pdf

410 PDF pages · hash `65YPUE7/wuprE9tMpS7NAFSijYw=` · books: abh08t (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–383 | abh08t print 2.1–2.378 |
| 384–410 | non-book: back matter |

### 1957 edition/5 - Tika_/Mohavicchedanī (abhidhammamātikā).pdf

520 PDF pages · hash `hBTMAUlTe7yejYTfZjx38itNhS0=` · books: abh09t · status: confirmed 2026-12-06 against the scan; the mapping fits the second text, and the first has no scan (#1205)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–503 | abh09t second run: Mohavicchedanī, print 1–488 |
| 504–520 | non-book: back matter |

- **This PDF holds only the Mohavicchedanī** (found 2026-12-06). abh09t's XML has two runs: the Abhidhammamātikāpāḷi (print 1–95, the first quarter of the file) and then the Mohavicchedanī (print 1–488). PDF 16 is Mohavicchedanī print 1 and PDF 503 is its print 488, whose content matches the end of the XML. The Abhidhammamātikāpāḷi is not in this PDF, and no PDF in the list holds it.
- Both runs use the 0. prefix. The mapping (print p → PDF p + 15) is right for the Mohavicchedanī; the old copy's entry, with missing pages 388–389, was written for it. [observed] Since #1205 the two texts are divs (`abh09t_1` the Abhidhammamātikāpāḷi, `abh09t_2` the Mohavicchedanī, tipitaka-xml #3412), and `Sources.cs` lists `abh09t_1` as having no scan, so View Source there opens a placeholder page instead of the Mohavicchedanī page with the same number.

### Anya/1. Visuddhimagga/1. Visuddhimagga-1.pdf

412 PDF pages · hash `18lOVyRAkmbHH3IqcQcws831CBY=` · books: e0101n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–376 | e0101n print 1–370 |
| 377–412 | non-book: back matter |

### Anya/1. Visuddhimagga/2. Visuddhimagga-2.pdf

395 PDF pages · hash `Fm9Qfy2kJy2ycao3cCp3dfq92s0=` · books: e0102n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–361 | e0102n print 1–356 |
| 362–395 | non-book: back matter |

### Anya/1. Visuddhimagga/3. Visuddhimagga-Mahāṭīkā-1.pdf

526 PDF pages · hash `icPznRGpIYzCjtQ7iEllrzTbiMo=` · books: e0103n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–7 | non-book: front matter |
| 8–468 | e0103n print 1–461 |
| 469–526 | non-book: back matter |

### Anya/1. Visuddhimagga/4. Visuddhimagga-Mahāṭīkā-2.pdf

569 PDF pages · hash `35OqLk4mrl6h2mECkhViYSDajpE=` · books: e0104n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–7 | non-book: front matter |
| 8–542 | e0104n print 1–535 |
| 543–569 | non-book: back matter |

### Anya/1. Visuddhimagga/5. Visuddhimagga-Nidānakathā.pdf

81 PDF pages · hash `yyF9LPznYslEuNeI3L0vja0u0nM=` · books: e0105n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1 | non-book: front matter |
| 2–74 | e0105n print 1–73 |
| 75–81 | non-book: back matter |

### Anya/2. Saṅgāyana-puccha vissajjanā/1. Dīghanikāya (Pu-Vi).pdf

257 PDF pages · hash `vQaiiHQNtglL2fUBMztrfScc2Y8=` · books: e0901n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–17 | non-book: front matter |
| 18–256 | e0901n print 1–239 |
| 257 | non-book: back matter |

### Anya/2. Saṅgāyana-puccha vissajjanā/2. Majjhimanikāya (Pu-Vi)_Vol 1.pdf

241 PDF pages · hash `CHJZ617oJ2s1wH2Vfs/yz1QvjMw=` · books: e0902n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–11 | non-book: front matter |
| 12–240 | e0902n print 1–229 |
| 241 | non-book: back matter |

- e0902n: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)
- Print 229 (PDF 240) is the last page of the volume: Burmese commentary only, after the last question and answer on print 228, so the XML has no marker for it. The PDF mapping is a straight run and reaches it correctly. [fsnow, 2026-12-06: "print 229 is actually the last page of the book, but the last Q&A are on 228"]

### Anya/2. Saṅgāyana-puccha vissajjanā/2. Majjhimanikāya (Pu-Vi)_Vol 2.pdf

275 PDF pages · hash `K/8vhEs4CZ3RceR+4r3Sr5qgeyU=` · books: e0902n (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–12 | non-book: front matter |
| 13–155 | e0902n print 2.1–2.143 |
| 156–271 | e0902n print 2.145–2.260 |
| 272–274 | non-book: Burmese text from print 261, not in the book |
| 275 | non-book: back cover |

- **Print 2.144 is missing from this scan** (found 2026-12-13): PDF 155 is print 143 and PDF 156 is print 145, which starts a new section of alternating Pāli and Burmese. 144 is probably a blank page. The mapping lists it as missing. A repaired copy with a placeholder (hash `InYBTdB36+cKnaAmYcmwP+KQxVU=`, 276 pages) was uploaded to SharePoint 2026-12-14.

### Anya/2. Saṅgāyana-puccha vissajjanā/3. Saṃyuttanikāya (Pu-Vi)_Vol 1.pdf

287 PDF pages · hash `ncALFOmQc504eYYBvkJyZc45RX4=` · books: e0903n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–286 | e0903n print 1–272 |
| 287 | non-book: back matter |

- e0903n: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)
- Print 272 (PDF 286) is the last page of the volume: Burmese only, after the last question and answer on print 271, so the XML has no marker for it. The straight-run mapping reaches it correctly. [fsnow, 2026-12-06: "print 272 is last, Burmese only"]

### Anya/2. Saṅgāyana-puccha vissajjanā/3. Saṃyuttanikāya (Pu-Vi)_Vol 2.pdf

342 PDF pages · hash `8VxAkb1jfR2M/XuMzDJmlMwP//o=` · books: e0903n (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–23 | non-book: front matter |
| 24–340 | e0903n print 2.1–2.317 |
| 341 | non-book: Burmese text, not in the book |
| 342 | non-book: back cover |

### Anya/2. Saṅgāyana-puccha vissajjanā/4. Aṅguttaranikāya (Pu-Vi)_Vol 1.pdf

383 PDF pages · hash `tMHPdaPxosZuTrd+pt8Ve/q/r6E=` · books: e0904n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–19 | non-book: front matter |
| 20–206 | e0904n print 1–187 |
| 207–380 | e0904n print 189–362 |
| 381–383 | non-book: back matter (PDF 381 is an unnumbered page) |

- e0904n: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)
- Print 188 is blank and was not scanned; it needs a placeholder after PDF 206. Until then the straight-run mapping opens every page from 188 on one PDF page late. [fsnow, 2026-12-06: "188 needs a blank page placeholder"]

### Anya/2. Saṅgāyana-puccha vissajjanā/4. Aṅguttaranikāya (Pu-Vi)_Vol 2.pdf

283 PDF pages · hash `Sk3+31thOEj02sBCTDBxs489590=` · books: e0904n (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–43 | e0904n print 2.1–2.35 |
| 44–141 | e0904n print 2.38–2.135 |
| 142–279 | e0904n print 2.138–2.275 |
| 280–281 | non-book: Burmese text, not in the book |
| 282 | non-book: back matter |
| 283 | non-book: back cover |

- **Print 2.36–2.37 and 2.136–2.137 are missing from this scan** (found 2026-12-13): PDF 43 is print 35, PDF 44 is print 38, PDF 141 is print 135 and PDF 142 is print 138. 37 and 137 carry text (they have page markers); the others may too. The mapping lists them as missing. A repaired copy with placeholders (hash `QC8p4z6BcIlASSnhYTxYhm/FCcw=`, 287 pages) was uploaded to SharePoint 2026-12-14; it needs a rescan of the four pages.

### Anya/2. Saṅgāyana-puccha vissajjanā/5. Vinayapiṭaka (Pu-Vi)_Vol 1.pdf

257 PDF pages · hash `fnMv2rGpKj8Oc+l/qw6VG+xUuXQ=` · books: e0905n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–255 | e0905n print 1–241 |
| 256–257 | non-book: back matter |

- e0905n: page numbering starts over at 2.1, in a PDF of its own, mapped by volume (#546)
- Print 241 (PDF 255) is the last page of the volume and has no marker in the XML, like the Burmese-only last pages of e0902n and e0903n. The straight-run mapping reaches it correctly. [fsnow, 2026-12-06: "241 is the last page of the book"]

### Anya/2. Saṅgāyana-puccha vissajjanā/5. Vinayapiṭaka (Pu-Vi)_Vol 2.pdf

303 PDF pages · hash `2vFS5vIiD3mCeaLHSdX4pNCggXs=` · books: e0905n (volume 2) · status: confirmed 2026-12-13 against the scan (#546)

| PDF pages | content |
|---|---|
| 1–18 | non-book: front matter |
| 19–300 | e0905n print 2.1–2.282 |
| 301 | non-book: print 283, Burmese text, not in the book |
| 302–303 | non-book: back matter |

- Print 2.283 (PDF 301) is all Burmese, outside the book. [fsnow, 2026-12-13: "the last book ends on PDF 301 / print 283, but that is all Burmese"]

### Anya/2. Saṅgāyana-puccha vissajjanā/6. Abhidhammapiṭaka (Pu-Vi).pdf

178 PDF pages · hash `EiQgmqyNruX07deNYJFaNP119GY=` · books: e0906n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–7 | non-book: front matter |
| 8–176 | e0906n print 1–169 |
| 177–178 | non-book: back matter |

- Print 168–169 (PDF 175–176) end the volume and have no markers in the XML, like the Burmese-only last pages of the other Pu-Vi volumes. The straight-run mapping reaches them correctly. [fsnow, 2026-12-06: "the book ends on print 169, followed by back matter"]

### Anya/3. Leḍī sayāḍo gantha-saṅgaho/1. Niruttidīpanī.pdf

877 PDF pages · hash `p6/u4+7eChnup1mC91gGjmKCzwI=` · books: e0201n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–111 | non-book: front matter |
| 112–674 | e0201n print 1–563 |
| 675–877 | non-book: back matter (mostly a word index) |

### Anya/3. Leḍī sayāḍo gantha-saṅgaho/3. Anudīpanīpāṭha.pdf

332 PDF pages · hash `2xYNGLOjue5Lm6/mbym0Jm1oYyk=` · books: e0401n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–7 | non-book: front matter |
| 8–331 | e0401n print 1–324 |
| 332 | non-book: back matter |

### Anya/3. Leḍī sayāḍo gantha-saṅgaho/4. Paṭṭhānuddesa dīpanīpāṭha_printed.pdf

635 PDF pages · hash `Tp7Vvfi0LjEBcWS0roIvIfJigRc=` · books: e0501n · status: checked 2026-12-06; mapping pending (the edition the markers come from is not on SharePoint)

| PDF pages | content |
|---|---|
| 1–175 | non-book: Burmese and English (the PDF is mostly Burmese and English) |
| 176– | Paṭṭhānuddesa dīpanīpāṭha (Pāli), starting at this print's page 124 |

- **Three editions, three paginations** [fsnow, 2026-12-06]:
  - The XML (Myanmar markers): pages 465–506, 42 pages.
  - This printed PDF: the Pāli text is print 124–171, 48 pages, at PDF 176–223. "The Paṭṭhānuddesa dīpanīpāṭha (Pali) starts at PDF 176, print 124"; "the last page of the book is print 171, PDF 223".
  - `4. Paṭṭhānuddesa dīpanīpāṭha_electronic ed.pdf` (60 pages, hash `vKY6iV6WeE+IJ3LTAZ/zYN8I0UU=`, currently unmapped): print 1–57 at PDF 4–60, ending with the same final paragraph ("Mrammaraṭṭhe …").
- Because the page breaks differ, no constant offset maps the XML to either PDF beyond the first page. Today's mapping (start 176) sends page p to PDF p + 175. That is right for nothing: 465 should open PDF 176. [observed]
- **Summary** [fsnow, 2026-12-06]: "Clearly there is another print where the Pali begins at page 465. But we don't have it. We do have two other very good scans of differently numbered prints with different page breaks. I will take this to the team."
- The maintainer is taking this to the team; the mapping waits for that outcome. Ideas discussed so far:
  - [fsnow] "let's link both", "and do the page offset math".
  - [suggestion] Spread the 42 XML pages proportionally over each PDF's text with `pageOverrides`. Both ends would be exact and the pages between them within a page or two: printed PDF 176–223, electronic PDF 4–60.
  - [observed] Linking two PDFs to one book needs code, because today a book has one PDF per source type.

### Anya/4. Buddha-vandanā gantha-saṅgaho/1. Namakkāraṭīkā.pdf

240 PDF pages · hash `sjikovdl8GYqJbGxqQ3jLzOA7gc=` · books: e0601n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–13 | non-book: front matter |
| 14–239 | e0601n print 1–226 |
| 240 | non-book: back matter |

### Anya/4. Buddha-vandanā gantha-saṅgaho/2. Mahāpaṇāmapāṭha.pdf

222 PDF pages · hash `APfsKdS3hOvm3XqrcFmdoiq66n4=` · books: e0602n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–43 | non-book: front matter, mostly Burmese prose (print 1–40) |
| 44–219 | e0602n print 41–216 |
| 220–222 | non-book: back matter |

- Print 215–216 (PDF 218–219) end the book and are Burmese, so the XML has no markers for them. The straight-run mapping reaches them correctly. [fsnow, 2026-12-06: "print 216 is the last page. the last couple of pages are Burmese"]

### Anya/5. Vaṃsa-gantha-saṅgaho/3. Sāsanavaṃsappadīpikā.pdf

204 PDF pages · hash `jhjEF3U+5MZM12s8GX7BWa31sg0=` · books: e0702n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–15 | non-book: front matter |
| 16–202 | e0702n print 1–187 |
| 203–204 | non-book: back matter |

- **Print 186 and 187 (PDF 201–202) are "missing from this scan" placeholders and need a rescan.** They are the last two pages of the book. The scan stops at print 185 (PDF 200), mid-sentence: "…Buddhassa bhagavato parinibbānato dvisatādhikānaṃ dvinnaṃ". The mapping is correct. [fsnow, 2026-12-06]

### Anya/5. Vaṃsa-gantha-saṅgaho/4. Chakesadhātuvaṃsa.pdf

116 PDF pages · hash `TsEk3zsMaT3Dm0xP4VnvbqHEsoE=` · books: e0704n · status: confirmed 2026-12-17 (first and last book page checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: not identified (print 1–8 would be PDF 2–9) |
| 10–28 | e0704n print 9–27 |
| 29–116 | non-book: not identified |

- e0704n was transcribed from this print in 2026-12 (VipassanaTech/tipitaka-xml#3420). Its Myanmar page markers stand at the page boundaries, not in footnote position (#1222). Print 9 is PDF 10 and print 27 is PDF 28. [fsnow, 2026-12-17]

### Anya/5. Vaṃsa-gantha-saṅgaho/2. Mahāvaṃsa (Vol-1).pdf

399 PDF pages · hash `uBf/vd4TenEO5I00YLCQfZMwxDo=` · books: e0703n · status: confirmed 2026-12-06 (start, end and the three duplicate markers checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–398 | e0703n print 1–392 |
| 399 | non-book: back matter |

- **Three duplicate page markers (fixed in tipitaka-xml).**
  - The XML has two markers each for print 120, 217 and 307. In each pair, the first sits in the last verse of a chapter and the second in verse 1 of the next chapter, after its heading. That is 600–935 characters later, still on the same printed page.
  - Print 120 is checked against the scan: it begins at verse 59 ("59. Taṃ etaṃ atisāhasaṃ…"), the next chapter's heading and verse 1 are partway down the page, and print 121 begins where its marker is ("7. Pañcasatā neva mādi-vihāre…"). So the second 120 marker is spurious. [fsnow, 2026-12-06]
  - 217 and 307 are checked the same way: each begins at the marker in the chapter's last verse (126 and 158), with the next chapter's heading and verse 1 partway down the page. Their second markers are spurious too. [fsnow, 2026-12-06]
  - Fixed 2026-12-06: the three spurious markers were removed in tipitaka-xml and merged. [fsnow: "I had kestrel-tipitaka-xml remove those 3 markers. It is merged"] The installed corpus updates when the app next syncs the XML.
  - The PDF mapping is unaffected: navigation goes to the first marker. Only the page readout repeats while scrolling.

### Anya/6. Byākaraṇa gantha-saṅgaho/2. Moggallānabyākaraṇaṃ.pdf

309 PDF pages · hash `sckMMFmk0rk0cYEbv/fuv5ELil4=` · books: e0801n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–16 | non-book: front matter |
| 17–308 | e0801n print 1–292 |
| 309 | non-book: back matter |

### Anya/6. Byākaraṇa gantha-saṅgaho/1. Kaccāyanabyākaraṇaṃ_1990.pdf

421 PDF pages · hash `h4zMr6hKfAlt3BTmpsdKrZM8xBk=` · books: e0802n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–16 | non-book: front matter |
| 17–331 | e0802n print 1–315 |
| 332–421 | non-book: back matter and Burmese content, possibly a Burmese translation of Kaccāyanabyākaraṇaṃ [fsnow, 2026-12-06] |

### Anya/6. Byākaraṇa gantha-saṅgaho/3. Saddanītippakaraṇaṃ (padamālā).pdf

473 PDF pages · hash `40QxhPfst+iHQ8fVJWp9WRSpDWQ=` · books: e0803n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–4 | non-book: front matter |
| 5–422 | e0803n print 1–418 |
| 423–473 | non-book: back matter |

### Anya/6. Byākaraṇa gantha-saṅgaho/4. Saddanītippakaraṇaṃ (dhātumālā).pdf

472 PDF pages · hash `bXLU2EihugNPUJUiGrCsLY6Ggbs=` · books: e0804n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–7 | non-book: front matter |
| 8–398 | e0804n print 1–391 |
| 399–472 | non-book: back matter (a long word index) |

### Anya/6. Byākaraṇa gantha-saṅgaho/6. Padarūpasiddhi.pdf

575 PDF pages · hash `wgzDdFzkDTODgLm2tFCATxxtDQM=` · books: e0805n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–35 | non-book: front matter |
| 36–457 | e0805n print 1–422 |
| 458–575 | non-book: back matter |

### Anya/6. Byākaraṇa gantha-saṅgaho/7. Moggallānapañcikā.pdf

292 PDF pages · hash `5HiS/3nQmpYUs/i2wawFgX6/D/A=` · books: e0806n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–3 | non-book: front matter |
| 4–289 | e0806n print 1–286 |
| 290–292 | non-book: back matter |

### Anya/6. Byākaraṇa gantha-saṅgaho/8. Payogasiddhipāṭha.pdf

322 PDF pages · hash `a9hUZ+xsOICQNK4BjcO+peIxu2g=` · books: e0807n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–16 | non-book: front matter |
| 17–320 | e0807n print 1–304 |
| 321–322 | non-book: back matter |

### Anya/6. Byākaraṇa gantha-saṅgaho/9. Vuttodaya 10. Abhidhānappadīpikāpātha 12. Subodhālaṅkāro.pdf

263 PDF pages · hash `k9xBQOYvUMDjuKy8egBBCIgF2Yc=` · books: e0808n, e0809n, e0811n · status: checked 2026-12-07; e0809n's mapping is wrong (its markers follow another edition)

| PDF pages | content |
|---|---|
| 1–8 | non-book: front matter |
| 9–159 | e0809n: this scan's print 1–151 (the XML's markers 1–99 follow another edition; see below) |
| 160–212 | non-book: back matter of e0809n |
| 213–248 | e0811n (text starts at PDF 213; markers 156–190 at PDF 214–248) |
| 249–259 | e0808n (Vuttodaya): this scan's print 243–253; the text starts at PDF 249, before its first marker (192, at PDF 250) [fsnow, 2026-12-07] |
| 260–263 | non-book: back matter |

- **e0809n's page markers follow another edition** [fsnow, 2026-12-06/07]:
  - The book starts at PDF 9, print 1, and runs to print 151 at PDF 159. Back matter runs through PDF 212, and PDF 213 begins e0811n.
  - The XML's 99 markers do not line up with this scan. Its page 21 is this scan's print 30: "Print page 30 has paras 236 to 244 which in our text are after page marker 21". Its page 67 (paragraph 810) is print 99: "PDF 107 / print 99 has the content up to and including paragraph 810".
  - So the XML's pages are about 1.5 times fuller than this scan's. As with e0501n, the edition the markers come from is not among the SharePoint PDFs. "Again, we have a case where the page markers do not line up with our printed book."
  - Today's mapping (start 9) is right only at print 1. Every later marker opens a page too early, increasingly so (XML 99 opens PDF 107, which is print 99 of the scan, while the text is at print ~151).
- e0808n and e0811n were checked 2026-11-28: their markers are 52 below this scan's print pages, at the same breaks (see the comment in `Sources.cs`).

### Anya/6. Byākaraṇa gantha-saṅgaho/11. Abhidhānappadīpikāṭīkā.pdf

763 PDF pages · hash `v3+9eA8+RfZxMPc7f0aBWFbWxpU=` · books: e0810n · status: confirmed 2026-12-07 (start, end and the three unmarked pages checked against the scan)

| PDF pages | content |
|---|---|
| 1–20 | non-book: front matter, including a Pāli Nidānakathā at PDF 3–18 (not in the XML) [fsnow, 2026-12-07] |
| 21–641 | e0810n print 1–621 |
| 642–763 | non-book: back matter |

- **XML fix (tipitaka-xml): three missing page markers.** Print 230, 538 and 556 (PDF 250, 558, 576) are text pages with no marker in the XML; the other session is adding them. [fsnow, 2026-12-07: "print 230 with text. The other session will add that marker."] The straight-run mapping is already correct, because every page is in the scan. [observed]

### Anya/6. Byākaraṇa gantha-saṅgaho/14a. Bālāvatāra gaṇṭhipadatthavinicchayasāra (Vol-1).pdf

hash `rK2criZgOVrqHKFKu9vgKyCYt8Y=` (uploaded 2026-12-16, duplicate scans already dropped) · books: e0813n volume 1 · status: checked 2026-12-16

- [observed, checked on screen with the maintainer 2026-12-16] Print 1 is PDF 160, 128 is PDF 287, 254 is PDF 413, 256 is PDF 415. The pages between 1 and 160 and after 415 were not looked at.

### Anya/6. Byākaraṇa gantha-saṅgaho/14b. Bālāvatāra gaṇṭhipadatthavinicchayasāra (Vol-2).pdf

559 PDF pages · hashes `2SPnZE1BbY8ZleBOrVCALD/1Yhg=` (original), `rxRN4wHckH93esplANU/OzBwSRc=` (repaired), `bBhySsq+hAHOfRbOymAlCr7yKPE=` (on SharePoint by 2026-12-15; renamed from "14. Bālāvatāra gaṇṭhipadatthavinicchayasāra.pdf" 2026-12-16) · books: e0813n volume 2 · status: checked 2026-12-16

| PDF pages | content |
|---|---|
| 1–32 | non-book: front matter |
| 33–427 | Bālāvatāra gaṇṭhipadatthavinicchayasāra volume 2, print 1–395, from paragraph 270 |
| 428–559 | not looked at |

- **History.** The PDF was linked to e0813n while the XML held volume 1 alone, and opened wrong text: [fsnow, 2026-12-07: "this PDF is volume two. It starts with para 270. e0813n.nrf.xml ends with 269"]. The link was removed (#841, #1198).
- **Volume 2 merged into e0813n.** [fsnow, 2026-12-15] "We decided to merge the new vol 2 book into vol 1. So that will be another book with one XML to 2 PDFs." [observed] VipassanaTech/tipitaka-xml#3413 appends volume 2 (markers 2.0001–2.0395) and renumbers volume 1's markers to 1.0001–1.0256. Both PDFs are mapped, one per volume.
- [observed, checked on screen with the maintainer 2026-12-16, version bBhy…] Print 1 is PDF 33, 200 is PDF 232, 395 is PDF 427.
- Layout: most pages carry Pāli at the top and Burmese below, so the Pāli of one page is short and the markers sit close together. [fsnow]

### Anya/7. Nīti-gantha-saṅgaho/6. Kavidappaṇanīti.pdf

278 PDF pages · hash `bPIamAcut7IVjHGGoGeesxCYlOA=` · books: e1001n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–30 | non-book: front matter, all in Burmese |
| 31–259 | e1001n print 1–229 |
| 260–278 | non-book: back matter |

- Print 1 (PDF 31) is where the text starts, with the Kavidappaṇanīti heading. [fsnow, 2026-12-07]
- **The XML opens with a Mātikā that is not in this scan.** Before print 1 the XML has a `book` heading "Kavidappaṇanīti", a `chapter` "Mātikā" and about 5,500 characters of verse. The scan's front matter is all Burmese. [fsnow: "I do not know where the Mātikā text comes from that opens this book."]
- **Heading markup (for tipitaka-xml)** [fsnow, 2026-12-07]: "The rend attributes aren't right here".
  - The Kavidappaṇanīti heading at print 1 is the big heading. It is `rend="subhead"` today.
  - "Ratanattayapaṇāma should be a body text size, centered, bold heading style. (and Paṇḍitakaṇḍa, etc.)". They are `rend="chapter"` today. [observed]

### Anya/7. Nīti-gantha-saṅgaho/5. Dhammanīti.pdf

152 PDF pages · hash `Fk0z7TYxKCpmSLmQROuVEF4t/Rc=` · books: e1003n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–2 | non-book: front matter |
| 3–149 | e1003n print 1–147 |
| 150–152 | non-book: back matter |

- This scan is a 1928 printing by the Hanthawaddy Press, Rangoon. [fsnow, 2026-12-07]

### Anya/7. Nīti-gantha-saṅgaho/4. Mahārahanīti.pdf

120 PDF pages · hash `baI3W6coq6p1Om/5WylLL3Mmfms=` · books: e1004n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–6 | non-book: front matter |
| 7–118 | e1004n print 1–112 |
| 119–120 | non-book: back matter |

### Anya/7. Nīti-gantha-saṅgaho/3. Sūrassatinīti.pdf

210 PDF pages · hash `1jgw5eeJxPGZlzLrY/lo5UjK0xo=` · books: e1007n · status: checked 2026-12-07; mapping off by one

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–13 | e1007n print 1–4 |
| 14–207 | e1007n print 6–199 (print 5 is not in the scan; PDF 29 is the placeholder for print 21) |
| 208–210 | non-book: back matter |

- e1007n: page numbering starts over at 2.1. No scan of part 2 has been found, so View Source opens a placeholder page there (#546).
- **Print 5 is missing from the scan, with no placeholder.** It belongs between PDF 13 (print 4) and PDF 14 (print 6). [fsnow, 2026-12-07: "That is 6. Print 5 is missing"]
- Print 1 is at PDF 10, not 9. "No, print 1 is on PDF 10. Before that is front matter".
- Print 21 is a "missing from this scan" placeholder at PDF 29 and needs a rescan.
- The first run ends at print 199 (PDF 207); print 197–199 have no markers. [fsnow]
- Today's mapping (start 9, straight run) opens print 1–4 one page early and print 6 onward one page late.
- For the current hash, the mapping should be start 10 with missingPages {5}, or start 10 after a placeholder is added for print 5 after PDF 13. [fsnow, checked 2026-12-07: PDF 12 is print 3, PDF 17 is print 9, PDF 19 is print 11, PDF 54 is print 46, PDF 103 is print 95, PDF 205 is print 197]
- Scan quality: very blurry from PDF 36 on; egret-cst already knows. Pāli verses are scattered through much longer Burmese commentary, so the Pāli is hard to find on the blurry pages. [fsnow]

### Anya/7. Nīti-gantha-saṅgaho/10. Cāṇakyanīti.pdf

87 PDF pages · hash `XKHEG/MaMiKyQ6M0OARe9i2K950=` · books: e1008n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–5 | non-book: front matter |
| 6–86 | e1008n print 1–81 |
| 87 | non-book: back matter |

- The last Pāli verse (110) is at the foot of print 80 (PDF 85). Print 81 (PDF 86) is the Burmese commentary on it, with no marker in the XML. Back matter follows. [fsnow, 2026-12-07]
- This scan is a 1955 Hanthawaddy Press publication. [fsnow, 2026-12-07]

### Anya/7. Nīti-gantha-saṅgaho/8. Naradakkhadīpanī.pdf

607 PDF pages · hash `rsuHyMFRUs1Z39tpkD1tIKAMvCw=` · books: e1009n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–10 | non-book: front matter |
| 11–13 | the book's Burmese opening (print 5–7), not in the XML |
| 14–604 | e1009n print 8–598 |
| 605–607 | non-book: back matter |

### Anya/7. Nīti-gantha-saṅgaho/9. Caturārakkhadīpanī and Kāyapaccavekkhana.pdf

381 PDF pages · hash `8tile1vFTl/1Vp1L961IPLoGYX4=` · books: e1010n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–26 | non-book: front matter |
| 27–380 | e1010n print 1–354 |
| 381 | non-book: back matter |

- The final Pāli verse is on print 353 (PDF 379). Print 354 (PDF 380), the book's last page, is all Burmese and has no marker. [fsnow, 2026-12-07]

### Anya/8. Pakiṇṇaka-gantha-saṅgaho/1. Rasavāhinī.pdf

190 PDF pages · hash `qQ/TKHaia2rLtC5gPssOxqO96Vg=` · books: e1101n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–187 | e1101n print 1–173 |
| 188–190 | non-book: back matter |

- The front matter credits the edition, in a translation by another agent of a passage the maintainer had it transcribe: "Taungpauk-Ganthavacaka Ashin Janindabhivamsa has thoroughly translated, edited, and caused to be printed in Burmese script this treatise, which was [originally] composed in Sinhalese script." [fsnow, 2026-12-07]

### Anya/8. Pakiṇṇaka-gantha-saṅgaho/3. Vessantaragīti.pdf

226 PDF pages · hash `Y3xeBHpximcB4nfpUby1NCzAlMU=` · books: e1103n · status: confirmed 2026-12-05 (last book page and back matter checked against the scan)

| PDF pages | content |
|---|---|
| 1–9 | non-book: front matter |
| 10–225 | e1103n print 1–216 |
| 226 | non-book: back matter |

### Anya/9. Sihaḷa-gantha-saṅgaho/1. Moggallāna vuttivivaraṇapañcikā (with Moggallānabyākaraṇaṃ).pdf

531 PDF pages · hash `cguoynork6BW7nL19KG4ReTc47M=` · books: e1201n · status: checked 2026-12-07: **the scan's text does not match the XML**

| PDF pages | content |
|---|---|
| 1–47 | front matter; PDF 5–16 are Pāli [fsnow] |
| 48– | the scan's text, starting at its print 33: "Vuttivivaraṇa-pañcikā sametaṃ Moggallāna byākaraṇaṃ, Paṭhamo saññādi kaṇḍo" [fsnow] |
| 428–531 | non-book: back matter |

- **The scan is the pañcikā (commentary); the XML is not.** [fsnow, 2026-12-07: "The content does not match the book shown at left."]
  - [fsnow, read by other agents] The scan's print 33 (PDF 48) opens with the verse the XML also opens with, in a variant reading ("Siddhamiddhaguṇaṃ" against the XML's "Saddhammiddhaguṇaṃ"). It goes on to introductory stanzas: "Mahādayo yo janatāhitāya …" to "… Saṃvaṇṇanaṃ dāni samārabheyya", and on PDF 49 "Taṃ sārabhūtaṃ vipulaggahīti …".
  - [fsnow, read by other agents] Then a commentary on that verse: "… ratanattayappaṇāmābhidheyyassa … vākya māha siddhamiddhādi …", with an explanation of "tathāgata" quoting "Yatheva lokamhi vipassidādayo …".
  - [observed] The XML (e1201n, 180k characters, "Other" page markers 1–380) goes straight from the opening verse to the grammar's rules with a short explanation: "akārādayo nigghītantā tecattālīsakkharā vaṇṇā nāma honti …", "dasādo sarā. Tatthādimhi dasa vaṇṇā sarā nāma honti …". That is sutta with vutti.
  - [observed, 2026-12-07] Searching the installed corpus finds none of the scan's commentary: "mahādayo", "siddhamiddhādi", "ratanattayappaṇāma" and "vipassidādayo sabbañña" do not occur in e1201n, in e0801n (Moggallānabyākaraṇaṃ), or in any other book. A verse from print 33 transcribed by another agent also had no hits. [fsnow]
  - So the XML's "Other" page numbers (1–380) cannot refer to this scan. Its print pages start at 33 with a different, longer text. Today's mapping (start 48, Other pages) opens the commentary for every page.
- **Decision** [fsnow, 2026-12-07]: "Remove it". [observed] e1201n's source entry is removed from `Sources.cs` (#1198); the PDF stays unmapped.

### Anya/9. Sihaḷa-gantha-saṅgaho/3. and 5. Dāṭhāvaṃsa_Dhātuvaṃsa.pdf

286 PDF pages · hash `2E5HuWApCBHzLHgNPLX+C9xpzcg=` · books: e1203n, e1205n · status: both checked 2026-12-07; both sets of markers follow another edition

| PDF pages | content |
|---|---|
| 1–14 | non-book: front matter |
| 15–122 | e1203n (Dāṭhāvaṃsa), this scan's print 1–108 |
| 123–124 | print 109–110: five four-line Pāli verses after the book's end |
| 125–126 | Dhātuvaṃsa title page and what follows it (PDF 126 not described) |
| 127–144 | a different book, this scan's print 113–130; not identified [fsnow] |
| 145–276 | e1205n (Dhātuvaṃsa): this scan's print 131–262 [fsnow] |
| 277–286 | non-book: back matter |

- **Dāṭhāvaṃsa (e1203n)** [fsnow, 2026-12-07]:
  - PDF 15 is print 1. The book ends on PDF 122 (print 108) with verse 415, the XML's last, and "Dāṭhāvaṃso niṭṭhitā", which the XML lacks.
  - Print 109–110 hold five four-line Pāli verses. (The maintainer wrote "print 109 - 100"; read here as 109–110.)
  - PDF 125 is the Dhātuvaṃsa title page, transcribed by another agent: "Kakusandhatherena viracitā / Sīhaḷagantha saṅgaho / Dhātuvaṃsakathā / (pe mū)". "pe mū" (Burmese) means printed from a palm-leaf manuscript.
- **e1203n's "Other" markers follow a different edition.** Here are the verses at the top of the scan's pages, read by the maintainer, against the last verse before the XML's marker of the same number [observed]:

  | page | scan | XML |
  |---|---|---|
  | 56 (PDF 70) | 212 | 228 |
  | 70 (PDF 84) | 266 | 287 |
  | 84 (PDF 98) | 320 | 332 |
  | 108 (PDF 122) | 415 (the end) | 407 |

  - The scan holds a steady ~3.9 verses a page; the XML's pages hold 4–5 early and ~3 later. So the straight-run mapping (start 15) is off by up to about five pages, in both directions.
  - PDF 70's page number may read 96: ၅ and ၉ look alike. PDF 70 sits where print 56 falls in a straight run.
- **Dhātuvaṃsa (e1205n): its "Other" markers follow another edition too.** The scan sets the text about twice as loosely as the XML's pages (see the anchors below), so the straight-run mapping (start 145) falls further behind with every page.
- **Markup against the scan (for tipitaka-xml)**, compared from PDF 145 to 157 [fsnow, 2026-12-07]: "There are a lot of differences in paragraph breaks, there are missing headings, and much of the formatting is wrong. Gathas are not formatted correctly, for example."
- **Dhātuvaṃsa anchors, scan against XML** [fsnow for the scan; observed for the XML]:

  | point | scan (print) | XML ("Other" page) |
  |---|---|---|
  | start | 131 (PDF 145) | 1 |
  | 3. Dhātuparamparākathā | 182 (PDF 196) | 24 |
  | 4. Pakiṇṇakakathā | 198 (PDF 212) | 33 |
  | 5. Dhātunidhānādhikāro | mid-page on 217 (PDF 231) | 45 |
  | verse "Adiṭṭhapubbaṃ satthussa pāṭihīraṃ mahājanā" | 243 (PDF 257) | 60 |
  | end ("… Paññāvantānaṃ aggo bhavatu.") | top of 262 (PDF 276) | 72 |

  - The scan runs at about 1.7–2.2 pages per XML page throughout. So it looks like the same text, more loosely set, and not a different text.
  - The scan's text ends at the top of print 262 (PDF 276), with the XML's last verse and "Paññāvantānaṃ aggo bhavatu." [fsnow, 2026-12-07] That is 132 scan pages for the XML's 72.
  - The scan numbers the verses in this section; the XML does not. [fsnow, 2026-12-07]
  - With these anchors, a per-page table could map it, as proposed for e1203n. [suggestion]
- **Proposed fix (draft, not sent)** [suggestion]: a `pageOverrides` table that takes each XML page's verse and interpolates the scan's print page from the checked anchors. The draft is in the session scratchpad. It needs at least one more anchor between print 1 and 56 before it is trusted.

### Anya/9. Sihaḷa-gantha-saṅgaho/9. Telakaṭāhagāthā Pali Burmese English.pdf

149 PDF pages · hash `GqsVUizFHF+5cnculD6MuQhsmfE=` · books: e1209n · status: checked 2026-12-07; mapping wrong after the first page

| PDF pages | content |
|---|---|
| 1–19 | non-book: front matter |
| 20–147 | e1209n: this scan's print 9–136; each verse with Burmese and English |
| 148–149 | non-book: back matter |

- PDF 20 is the first page of text: this scan's print 9 (page numbers at the foot of the page). [fsnow, 2026-12-07]
- **Verse numbers are off by one at first.** The scan's verse 1 is the XML's verse 2; by verse 25 they are back in step. The XML's first verse does not occur in the scan. [fsnow: "We have noted this elsewhere"]
- **The XML's "Other" pages follow another edition.** It holds about 3 verses a page (32 pages, 100 verses). The scan gives each verse its Burmese and English, at about 1.3 PDF pages a verse: verse 25 is at PDF 51, and Pāli verse 100 is at PDF 146. The last page, PDF 147 (print 136), is English and Burmese. [fsnow, 2026-12-07]
- So today's mapping (start 20, straight run to PDF 51) is right only for page 1. A per-page table from the XML's verse at each marker would map it, as proposed for e1203n. [suggestion]

### Anya/6. Byākaraṇa gantha-saṅgaho/5. Saddanītippakaraṇaṃ (suttamālā).pdf

492 PDF pages · hash `XgMxtE2phHuOkMtDAAHa3PPFGPA=` · books: e0814n · status: drafted from the page markers

| PDF pages | content |
|---|---|
| 1–492 | non-book: front matter |

- e0814n: no Myanmar page markers (#1179); print 1 is PDF 1, its end is unknown

## Unmapped PDFs

[observed] PDFs in the 1957, 2010 and Añña folders that no book in `Sources.cs` maps to, as of 2026-12-03. The second volumes of books that start their page numbering over were mapped on 2026-12-13 (#546) and are listed above.

| PDF | pages | hash |
|---|---|---|
| 1957 edition/5 - Tika_/Abhidhammatthasaṅgahapāḷi 2012.pdf | 252 | `IjzNPj12ryvv34erYx5UAr/USKw=` |
| 1957 edition/5 - Tika_/Abhidhammatthasaṅgahapāḷi_dhammadownload.pdf | 221 | `FIPvEkRSgOQI5bsHOQjfQxpXLMs=` |
| 1957 edition/5 - Tika_/Khuddasikkha_Puranatika_Abhinavatika.pdf | 364 | `KbbUA89ceYuE6kUuypgvLj1EGOw=` |
| 1957 edition/5 - Tika_/Pacityadiatthakatha_atthayojana.pdf | 459 | `XO1uES33XKfO6tgBpDlL0n+iqHc=` |
| 1957 edition/5 - Tika_/Vinayavinicchaya Tika Part 1_original.pdf | * | `Ab0cjOgrqdCmv1RkE81PAZt0xAo=` |
| 1957 edition/5 - Tika_/Vinayavinicchaya Tika Part 2_original.pdf | * | `z0t/DOKxopufP2W9Qn2DBNctJIU=` |
| 2010 edition/Mula/022-Apadānapāḷi – 2 Buddhavaṃsa- Cariyāpiṭakapāḷi (2005).pdf | 496 | `ORFBtEZhqsSFKUcj0zrjb0rfCH4=` |
| Anya/2. Saṅgāyana-puccha vissajjanā/1. Dīghanikāya (Pu-Vi) + 10 pages.pdf | 265 | `8ULn13O6XW71D/wgMEHugFus3MY=` |
| Anya/3. Leḍī sayāḍo gantha-saṅgaho/4. Paṭṭhānuddesa dīpanīpāṭha_electronic ed.pdf | 60 | `vKY6iV6WeE+IJ3LTAZ/zYN8I0UU=` |
| Anya/4. Buddha-vandanā gantha-saṅgaho/9. Buddhasahassanāmavālī.pdf | 63 | `dWmEHt0BMX319Fmu6bymg21vSzo=` |
| Anya/5. Vaṃsa-gantha-saṅgaho/2. Mahāvaṃsa (Vol-2).pdf | 333 | `PTKdvy0R2nUt1ciWTatvYpeXPGg=` |
| Anya/5. Vaṃsa-gantha-saṅgaho/3. Sāsanavaṃsappadīpikā_VRI.pdf | 201 | `y3RpbLA/G2dpwQHGSpkRn+Z9Irs=` |
| Anya/6. Byākaraṇa gantha-saṅgaho/1. Kaccāyanabyākaraṇaṃ_1974.pdf | 430 | `nbO1DRz/RPNhEOTMmGHASjD4sUs=` |
| Anya/6. Byākaraṇa gantha-saṅgaho/Kaccāyana and Padarūpasiddhi documents for correction/1. Kaccāyanabyākaraṇaṃ_comparison.pdf | 120 | `faf1gsdNjzivq5C0dLgF4be27FQ=` |
| Anya/6. Byākaraṇa gantha-saṅgaho/Kaccāyana and Padarūpasiddhi documents for correction/1. Kaccāyanabyākaraṇaṃ_edited printed from CST 4.1.pdf | 343 | `CkSAqU5QhH+QfXXqqMz7W2/IUuc=` |
| Anya/6. Byākaraṇa gantha-saṅgaho/Kaccāyana and Padarūpasiddhi documents for correction/1. Kaccāyanabyākaraṇaṃ_original printed from CST 4.1.pdf | 342 | `WMTiCo7X4pMFVBOVhZKosOSMF6s=` |
| Anya/6. Byākaraṇa gantha-saṅgaho/Other grammar books not yet in CST/Mukhamattadīpanī or Nyāsa/Vimalabuddhi_-_Nyasa_path_1933_text.pdf | 525 | `C2eOeohuL91s82Jhb+5+pbuJpZU=` |
| Anya/7. Nīti-gantha-saṅgaho/10. Cāṇakyanīti (better).pdf | 88 | `p9tdXAcDAmTpngbVSgs75Z3Mh7U=` |
| Anya/7. Nīti-gantha-saṅgaho/11. Rājanīti.pdf | 60 | `HAirTwXXXICXByp1xCgKg/JEwv0=` |
| Anya/8. Pakiṇṇaka-gantha-saṅgaho/4. Parittadīpanī.pdf | 270 | `aLgHp96wstZb9FrlZMSyeNJ1HnM=` |
| Anya/9. Sihaḷa-gantha-saṅgaho/3. and 5. Dāṭhāvaṃsa_Dhātuvaṃsa_VRI.pdf | 289 | `//NcofWgadoVhKKbsjfePP/+BT0=` |
