import os
import shutil
from typing import SupportsIndex
from selenium.webdriver.chrome.options import Options
from undetected_chromedriver import Chrome
from selenium import webdriver
from selenium.webdriver.common.by import By
from selenium.webdriver.support.ui import WebDriverWait
from selenium.webdriver.support.expected_conditions import (
    presence_of_all_elements_located,
    WebElement,
)
from pyquery import PyQuery as pq
from contextlib import closing
from result import Ok, Err, Result
from multiprocessing import Pool, current_process


def download_html(
    driver: Chrome, url: str, by: str, selector: str, wait_second: int, max_retry: int
) -> Result[tuple[str, list[WebElement]], Exception]:
    for attempt in range(1 + max_retry):
        try:
            driver.get(url)
            wait_elements: list[WebElement] = WebDriverWait(driver, wait_second).until(
                presence_of_all_elements_located((by, selector))
            )
            return Ok((driver.page_source, wait_elements))
        except Exception as exception:
            if attempt == max_retry:
                print(f"Attempt {attempt} for URL {url} failed: {exception}.")
                return Err(exception)


def read_lines(file_path: str) -> Result[list[str], bool]:
    if os.path.isfile(file_path):
        with open(file_path, encoding="utf-8") as file:
            return Ok(file.read().splitlines())
    return Err(False)


def download_summaries(
    start: SupportsIndex,
    stop: SupportsIndex,
    directory: str,
    driver: Chrome,
    wait_second: int,
    max_retry: int,
) -> list[str]:
    detail_urls_file_path: str = os.path.join(directory, f"Preferred.Detail.txt")
    os.makedirs(directory, exist_ok=True)

    read_lines_result: Result[list[str], bool] = read_lines(detail_urls_file_path)
    if read_lines_result.is_ok():
        return read_lines_result.ok_value

    all_detail_urls: list[str] = []

    for index in range(start, stop):
        file_path: str = os.path.join(directory, f"Preferred.Summary.{index}.log")
        if os.path.isfile(file_path):
            d: pq = pq(filename=file_path)
            existing_detail_urls: list[str] = [
                (href := a.attr("href"))
                for a in d(".browse-movie-link").items()
                if href is not None
            ]
            all_detail_urls.extend(existing_detail_urls)
            continue

        url: str = f"https://yts.pw/browse-movies?page={index}"
        download_result: Result[tuple[str, list[WebElement]], Exception] = (
            download_html(
                driver,
                url,
                By.CSS_SELECTOR,
                ".browse-movie-link",
                wait_second,
                max_retry,
            )
        )
        if download_result.is_ok():
            page_html: str
            page_link_elements: list[WebElement]
            page_html, page_link_elements = download_result.ok_value
            page_detail_urls: list[str] = [
                (href := element.get_attribute("href"))
                for element in page_link_elements
                if href is not None
            ]
            all_detail_urls.extend(page_detail_urls)
            with open(file_path, "w", encoding="utf-8") as file:
                file.write(page_html)

    with open(detail_urls_file_path, "w", encoding="utf-8") as file:
        file.write("\n".join(all_detail_urls))
    return all_detail_urls


def download_details(
    urls: list[str], directory: str, driver: Chrome, wait_second: int, max_retry: int
) -> None:
    for url in urls:
        name: str = url.split("/")[-1]
        file_path: str = os.path.join(directory, f"Preferred.Movie.{name}.log")
        os.makedirs(directory, exist_ok=True)
        if os.path.isfile(file_path):
            continue

        download_result: Result[tuple[str, list[WebElement]], Exception] = (
            download_html(
                driver,
                url,
                By.CSS_SELECTOR,
                "#mobile-search-input",
                wait_second,
                max_retry,
            )
        )

        if download_result.is_ok():
            page_html: str
            page_html, _ = download_result.ok_value
            with open(file_path, "w", encoding="utf-8") as file:
                file.write(page_html)


def start_driver(index: int = 0, is_loading_images: bool = False) -> Chrome:
    work_directory: str = os.path.join(
        temp_directory, f"undetected_chromedriver{index}"
    )
    user_directory: str = os.path.join(work_directory, "profile")
    driver_path: str = os.path.join(work_directory, "chromedriver.exe")
    os.makedirs(user_directory, exist_ok=True)
    if not os.path.exists(driver_path):
        shutil.copy2(base_driver_path, driver_path)

    options: Options = webdriver.ChromeOptions()
    options.add_argument(f"--driver-executable-path={driver_path}")
    options.add_argument(f"--user-data-dir={user_directory}")

    if not is_loading_images:
        options.add_experimental_option(
            "prefs", {"profile.managed_default_content_settings.images": 2}
        )
        options.add_argument("--blink-settings=imagesEnabled=false")

    driver: Chrome = Chrome(
        headless=False,
        options=options,
        driver_executable_path=driver_path,
        user_data_dir=user_directory,
        version_main=159,
    )
    return driver


def worker(index: int) -> None:
    process_name: str = current_process().name
    worker_start_page: int = start_page + index * (
        (stop_page - start_page) // max_workers
    )
    worker_stop_page: int = start_page + (index + 1) * (
        (stop_page - start_page) // max_workers
    )
    print(
        f"Worker {index} ({process_name}) processing pages {worker_start_page} to {worker_stop_page}"
    )

    with closing(start_driver(index)) as driver:
        all_detail_urls: list[str] = download_summaries(
            worker_start_page,
            worker_stop_page,
            download_directory,
            driver,
            wait_second,
            max_retry,
        )
        download_details(
            all_detail_urls, download_directory, driver, wait_second, max_retry
        )


base_driver_path: str = os.path.expanduser(
    r"~\AppData\Roaming\undetected_chromedriver\undetected_chromedriver.exe"
)
download_directory: str = r"D:\Files\Preferred"
temp_directory: str = r"D:\Temp"
wait_second: int = 30
max_retry: int = 3
start_page: int = 1
stop_page: int = 500
max_workers: int = 4

if __name__ == "__main__":
    if not os.path.exists(base_driver_path):
        with closing(Chrome()) as base_driver:
            pass

    with Pool(processes=max_workers) as pool:
        pool.map(worker, range(max_workers))
